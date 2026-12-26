using Microsoft.Extensions.DependencyInjection;
using Orux.Application;
using Orux.Application.RunCommands;
using Orux.Core;
using Orux.Core.Messaging;
using Orux.Hosting;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Exercises the production command pipeline against a real ledger.</summary>
public sealed class CommandPipelineTests
{
    private static readonly AdmitRun Request = new(
        "owner",
        new("echo", "orux-echo-v1", "hello", "key", null, "fingerprint"));

    /// <summary>Only the initial insert produces an event, even with concurrent retries.</summary>
    [Fact]
    public void ConcurrentRetriesProduceOneEvent()
    {
        using var db = new SqliteDatabase(":memory:");
        var probe = new Probe();
        using ServiceProvider services = Register(db, probe);
        ICommandBus commands = services.GetRequiredService<ICommandBus>();
        string[] ids = Enumerable.Range(0, 8).AsParallel().Select(
            _ => commands.Send<AdmitRun, Run>(Request).Value.RunId).ToArray();
        Run run = Assert.Single(db.Admission.List("owner"));
        Assert.Equal(run.RunId, Assert.Single(ids.Distinct()));
        Assert.Equal(1, probe.Count);
        Assert.Equal(1, probe.Followups);
    }

    /// <summary>A grant rejection after insertion rolls back without emitting events.</summary>
    [Fact]
    public void RejectedCommandDoesNotReserveTheKey()
    {
        using var db = new SqliteDatabase(":memory:");
        var probe = new Probe();
        using ServiceProvider services = Register(db, probe);
        ICommandBus commands = services.GetRequiredService<ICommandBus>();
        AdmitRun denied = Request with { Input = Request.Input with { GrantId = "missing" } };
        Result<Run> result = commands.Send<AdmitRun, Run>(denied);
        Assert.Equal(new Error(401, "unauthorized"), result.Error);
        Assert.Empty(db.Admission.List("owner"));
        Assert.Equal(0, probe.Count);
        Assert.Null(commands.Send<AdmitRun, Run>(Request).Error);
        Assert.Equal(1, probe.Count);
    }

    /// <summary>Rolls back the insert and discards pending events and wake notifications.</summary>
    [Theory]
    [InlineData("reject")]
    [InlineData("throw")]
    [InlineData("cycle")]
    [InlineData("cancel")]
    public async Task FailedEventLeavesNoRun(string mode)
    {
        using var db = new SqliteDatabase(":memory:");
        using var cancellation = new CancellationTokenSource();
        var probe = new Probe { Mode = mode, Cancel = cancellation.Cancel };
        using ServiceProvider services = Register(db, probe);
        ICommandBus commands = services.GetRequiredService<ICommandBus>();
        Result<Run> Send() => commands.Send<AdmitRun, Run>(Request, cancellation.Token);
        if (mode == "throw")
            Assert.Throws<InvalidOperationException>(() => Send());
        else if (mode == "cancel")
            Assert.Throws<OperationCanceledException>(() => Send());
        else
            Assert.Equal(mode == "reject" ? "rejected" : "domain_event_cycle", Send().Error?.Code);
        Assert.Empty(db.Admission.List("owner"));
        Assert.Equal(0, probe.Followups);
        using var waiting = new CancellationTokenSource();
        Task wake = db.Dispatch.WaitForWork(waiting.Token);
        Assert.False(wake.IsCompleted);
        waiting.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wake);
        probe.Mode = "";
        Run run = commands.Send<AdmitRun, Run>(Request).Value;
        Task committed = db.Dispatch.WaitForWork(CancellationToken.None);
        Assert.True(committed.IsCompletedSuccessfully);
        await committed;
        Assert.Equal(run.RunId, Assert.Single(db.Admission.List("owner")).RunId);
        Assert.Equal(1, probe.Followups);
    }

    /// <summary>Reads work without a ledger or transaction registration.</summary>
    [Fact]
    public void QueryNeedsNoWriter()
    {
        var registrations = new ServiceCollection();
        registrations.AddApplication();
        registrations.AddScoped<IQueryHandler<ReadNumber, int>, ReadNumberHandler>();
        using ServiceProvider services = registrations.BuildServiceProvider();
        IQueryBus queries = services.GetRequiredService<IQueryBus>();
        Assert.Equal(7, queries.Get<ReadNumber, int>(new(7)).Value);
    }

    /// <summary>Handlers cannot request other handlers, buses or transactions.</summary>
    [Fact]
    public void HandlersRemainIndependent()
    {
        Type[] forbidden =
        [
            typeof(ICommandBus), typeof(IQueryBus), typeof(IServiceProvider),
            typeof(IServiceScopeFactory), typeof(IUnitOfWork), typeof(IEventHandler),
            typeof(ICommandHandler<,>), typeof(IQueryHandler<,>), typeof(IEventHandler<>),
            typeof(ICommand<>),
        ];
        bool Forbidden(Type type) => forbidden.Contains(type)
            || type.IsGenericType && (forbidden.Contains(type.GetGenericTypeDefinition())
                || type.GenericTypeArguments.Any(Forbidden));
        foreach (Type type in typeof(AdmitRun).Assembly.GetTypes().Where(IsHandler))
        {
            foreach (System.Reflection.ParameterInfo argument in
                type.GetConstructors().SelectMany(c => c.GetParameters()))
            {
                Type dependency = argument.ParameterType;
                Assert.False(Forbidden(dependency) || IsHandler(dependency), type.FullName);
            }
        }
    }

    private static bool IsHandler(Type type) => type.IsClass && type.GetInterfaces().Any(
        i => i.IsGenericType && (i.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)
            || i.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)
            || i.GetGenericTypeDefinition() == typeof(IEventHandler<>)));

    private static ServiceProvider Register(SqliteDatabase db, Probe probe)
    {
        var registrations = new ServiceCollection();
        registrations.AddSingleton(db);
        registrations.AddOruxApplication();
        registrations.AddSingleton(probe);
        registrations.AddKeyedScoped<IEventHandler, Observe>(typeof(RunAdmitted));
        registrations.AddKeyedScoped<IEventHandler, Follow>(typeof(Followup));
        return registrations.BuildServiceProvider(true);
    }

    private sealed record ReadNumber(int Number) : IQuery<int>;

    private sealed class ReadNumberHandler : IQueryHandler<ReadNumber, int>
    {
        /// <inheritdoc />
        public Result<int> Handle(ReadNumber query, CancellationToken cancellation) =>
            Result<int>.Success(query.Number);
    }

    private sealed class Probe
    {
        internal string Mode { get; set; } = "";
        internal Action? Cancel { get; init; }
        internal int Count { get; set; }
        internal int Followups { get; set; }
    }

    private sealed record Followup : DomainEvent;

    private sealed class Observe(Probe probe, IEventSink events) : IEventHandler<RunAdmitted>
    {
        /// <inheritdoc />
        public Result<Unit> Handle(RunAdmitted item, CancellationToken cancellation)
        {
            probe.Count++;
            if (probe.Mode == "cycle")
                events.Add(item);
            else
                events.Add(new Followup());
            if (probe.Mode == "throw")
                throw new InvalidOperationException();
            if (probe.Mode == "cancel")
                probe.Cancel!();
            return probe.Mode == "reject"
                ? Result<Unit>.Failure(new(409, "rejected"))
                : Result<Unit>.Success(default);
        }
    }

    private sealed class Follow(Probe probe) : IEventHandler<Followup>
    {
        /// <inheritdoc />
        public Result<Unit> Handle(Followup item, CancellationToken cancellation)
        {
            probe.Followups++;
            return Result<Unit>.Success(default);
        }
    }
}
