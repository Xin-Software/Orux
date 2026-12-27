using Orux.Domain;
using Orux.Application.Administration;
using Microsoft.Extensions.DependencyInjection;
using Orux.Application;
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

    /// <summary>Application rejections reach both callers as typed failures.</summary>
    [Fact]
    public void LedgerHandlersReturnExpectedFailures()
    {
        using var db = new SqliteDatabase(":memory:");
        using ServiceProvider services = Register(db, new Probe());
        ICommandBus commands = services.GetRequiredService<ICommandBus>();
        IQueryBus queries = services.GetRequiredService<IQueryBus>();
        Run run = commands.Send<AdmitRun, Run>(Request).Value;
        Result<Run> hidden = queries.Get<GetRunQuery, Run>(new("other", run.RunId));
        Assert.Equal(new Error(404, "unknown_run"), hidden.Error);

        var save = new SaveMemoryCommand("owner", run.RunId, "first", 0);
        Assert.Equal(1, commands.Send<SaveMemoryCommand, MemoryRevision>(save).Value.Revision);
        Result<MemoryRevision> stale = commands.Send<SaveMemoryCommand, MemoryRevision>(save);
        Assert.Equal(new Error(409, "memory_conflict"), stale.Error);
        SaveMemoryCommand update = save with { Text = "second", ExpectedRevision = 1 };
        Assert.Equal(2, commands.Send<SaveMemoryCommand, MemoryRevision>(update).Value.Revision);
    }

    /// <summary>A rejected cancellation leaves the original run available to dispatch.</summary>
    [Fact]
    public void LedgerCommandRollsBackOnMiddlewareFailure()
    {
        using var db = new SqliteDatabase(":memory:");
        var registrations = new ServiceCollection();
        registrations.AddSingleton(db);
        registrations.AddOruxApplication();
        registrations.AddScoped<ICommandMiddleware<CancelRunCommand, Run>, RejectCancellation>();
        using ServiceProvider services = registrations.BuildServiceProvider(true);
        ICommandBus commands = services.GetRequiredService<ICommandBus>();
        IQueryBus queries = services.GetRequiredService<IQueryBus>();
        Run run = commands.Send<AdmitRun, Run>(Request).Value;
        Result<Run> result = commands.Send<CancelRunCommand, Run>(new("owner", run.RunId));
        Assert.Equal(new Error(409, "rejected"), result.Error);
        Assert.Equal("queued", queries.Get<GetRunQuery, Run>(new("owner", run.RunId)).Value.State);
        Assert.Equal("cancelled", db.Admission.Cancel("owner", run.RunId).State);
    }

    private sealed class RejectCancellation : ICommandMiddleware<CancelRunCommand, Run>
    {
        /// <inheritdoc />
        public Result<Run> Handle(
            CancelRunCommand command,
            Func<Result<Run>> next,
            CancellationToken cancellation)
        {
            Assert.Equal("cancelled", next().Value.State);
            return Result<Run>.Failure(new(409, "rejected"));
        }
    }

    /// <summary>All ledger requests have exactly one constructible handler.</summary>
    [Fact]
    public void LedgerRequestsResolveOnce()
    {
        using var db = new SqliteDatabase(":memory:");
        using ServiceProvider services = Register(db, new Probe());
        using IServiceScope scope = services.CreateScope();
        using ServiceProvider offline = AdministrationScope.Open(null, () => { });
        using IServiceScope admin = offline.CreateScope();
        foreach (Type request in typeof(AdmitRun).Assembly.GetTypes())
        {
            foreach (Type contract in request.GetInterfaces().Where(i => i.IsGenericType))
            {
                Type definition = contract.GetGenericTypeDefinition();
                if (definition != typeof(ICommand<>) && definition != typeof(IQuery<>))
                    continue;
                Type handler = definition == typeof(ICommand<>)
                    ? typeof(ICommandHandler<,>) : typeof(IQueryHandler<,>);
                Type type = handler.MakeGenericType(request, contract.GenericTypeArguments[0]);
                (IServiceScope owner, IServiceScope other) =
                    request.Namespace == typeof(ReadLedgerStatus).Namespace
                        ? (admin, scope) : (scope, admin);
                Assert.Empty(other.ServiceProvider.GetServices(type));
                object? instance = Assert.Single(owner.ServiceProvider.GetServices(type));
                Assert.NotNull(instance);
                Assert.Equal(request.Assembly, instance.GetType().Assembly);
                Assert.Equal(typeof(object), instance.GetType().BaseType);
                Assert.Equal(request.Namespace, instance.GetType().Namespace);
            }
        }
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
            typeof(ICommand<>), typeof(LedgerSession),
        ];
        bool Forbidden(Type type) => forbidden.Contains(type)
            || type.IsGenericType && (forbidden.Contains(type.GetGenericTypeDefinition())
                || type.GenericTypeArguments.Any(Forbidden));
        Assert.DoesNotContain(typeof(SqliteWriteContext).Assembly.GetTypes(), IsHandler);
        Assert.DoesNotContain(typeof(SqliteDatabase).Assembly.GetTypes(), IsHandler);
        IEnumerable<Type> types = typeof(AdmitRun).Assembly.GetTypes();
        foreach (Type type in types.Where(IsHandler))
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
