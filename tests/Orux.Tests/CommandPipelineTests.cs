using Xin.Libs.Results;
using Orux.Domain;
using Orux.Application.Administration;
using Microsoft.Extensions.DependencyInjection;
using Orux.Application;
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

    /// <summary>The shared buses preserve API errors and successful null results.</summary>
    [Fact]
    public async Task SharedBusesPreserveResults()
    {
        using ApplicationRuntime db = Open(new Probe());
        IServiceProvider services = db.Services;
        ICommandBus commands = services.GetRequiredService<ICommandBus>();
        IQueryBus queries = services.GetRequiredService<IQueryBus>();
        Run run = (await commands.SendAsync<AdmitRun, Run>(Request)).Require();
        Result<Run> hidden = await queries.GetAsync<GetRunQuery, Run>(new("other", run.RunId));
        Assert.True(hidden.IsFailure);
        ApiError error = Assert.Throws<ApiError>(() => hidden.Require());
        Assert.Equal(404, error.Status);
        Assert.Equal("unknown_run", error.Message);
        Result<Run?> missing = await queries.GetAsync<FindPriorRunQuery, Run?>(
            new("owner", "missing", "fingerprint"));
        Assert.True(missing.IsSuccess);
        Assert.Null(missing.Require());
    }

    /// <summary>Only the initial insert produces an event, even with concurrent retries.</summary>
    [Fact]
    public void ConcurrentRetriesProduceOneEvent()
    {
        var probe = new Probe();
        using ApplicationRuntime db = Open(probe);
        IServiceProvider services = db.Services;
        ICommandBus commands = services.GetRequiredService<ICommandBus>();
        string[] ids = Enumerable.Range(0, 8).AsParallel().Select(
            _ => commands.Send<AdmitRun, Run>(Request).Require().RunId).ToArray();
        Run run = Assert.Single(db.ListRuns("owner"));
        Assert.Equal(run.RunId, Assert.Single(ids.Distinct()));
        Assert.Equal(1, probe.Count);
        Assert.Equal(1, probe.Followups);
    }

    /// <summary>A grant rejection after insertion rolls back without emitting events.</summary>
    [Fact]
    public void RejectedCommandDoesNotReserveTheKey()
    {
        var probe = new Probe();
        using ApplicationRuntime db = Open(probe);
        IServiceProvider services = db.Services;
        ICommandBus commands = services.GetRequiredService<ICommandBus>();
        AdmitRun denied = Request with { Input = Request.Input with { GrantId = "missing" } };
        Result<Run> result = commands.Send<AdmitRun, Run>(denied);
        Assert.Equal(new RequestError(401, "unauthorized"), result.Error);
        Assert.Empty(db.ListRuns("owner"));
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
        using var cancellation = new CancellationTokenSource();
        var probe = new Probe { Mode = mode, Cancel = cancellation.Cancel };
        using ApplicationRuntime db = Open(probe);
        IServiceProvider services = db.Services;
        ICommandBus commands = services.GetRequiredService<ICommandBus>();
        Result<Run> Send() => commands.Send<AdmitRun, Run>(Request, cancellation.Token);
        if (mode == "throw")
            Assert.Throws<InvalidOperationException>(() => Send());
        else if (mode == "cancel")
            Assert.Throws<OperationCanceledException>(() => Send());
        else
            Assert.Equal(
                mode == "reject" ? "rejected" : "domain_event_cycle",
                Send().Error?.Message);
        Assert.Empty(db.ListRuns("owner"));
        Assert.Equal(0, probe.Followups);
        using var waiting = new CancellationTokenSource();
        Task wake = db.Wake.WaitForWork(waiting.Token);
        Assert.False(wake.IsCompleted);
        waiting.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wake);
        probe.Mode = "";
        Run run = commands.Send<AdmitRun, Run>(Request).Require();
        Task committed = db.Wake.WaitForWork(CancellationToken.None);
        Assert.True(committed.IsCompletedSuccessfully);
        await committed;
        Assert.Equal(run.RunId, Assert.Single(db.ListRuns("owner")).RunId);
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
        Assert.Equal(7, queries.Get<ReadNumber, int>(new(7)).Require());
    }

    /// <summary>Application rejections reach both callers as typed failures.</summary>
    [Fact]
    public void LedgerHandlersReturnExpectedFailures()
    {
        using ApplicationRuntime db = Open(new Probe());
        IServiceProvider services = db.Services;
        ICommandBus commands = services.GetRequiredService<ICommandBus>();
        IQueryBus queries = services.GetRequiredService<IQueryBus>();
        Run run = commands.Send<AdmitRun, Run>(Request).Require();
        Result<Run> hidden = queries.Get<GetRunQuery, Run>(new("other", run.RunId));
        Assert.Equal(new RequestError(404, "unknown_run"), hidden.Error);

        var save = new SaveMemoryCommand("owner", run.RunId, "first", 0);
        Assert.Equal(1, commands.Send<SaveMemoryCommand, MemoryRevision>(save).Require().Revision);
        Result<MemoryRevision> stale = commands.Send<SaveMemoryCommand, MemoryRevision>(save);
        Assert.Equal(new RequestError(409, "memory_conflict"), stale.Error);
        SaveMemoryCommand update = save with { Text = "second", ExpectedRevision = 1 };
        Assert.Equal(2, commands.Send<SaveMemoryCommand, MemoryRevision>(update)
            .Require().Revision);
    }

    /// <summary>A rejected cancellation leaves the original run available to dispatch.</summary>
    [Fact]
    public void LedgerCommandRollsBackOnMiddlewareFailure()
    {
        using ApplicationRuntime db = SqliteDatabase.Open(
            ":memory:",
            configure: di =>
                di.AddScoped<ICommandMiddleware<CancelRunCommand, Run>, RejectCancellation>());
        ServiceProvider Attach() => new ServiceCollection().AddSingleton(db)
            .AddOruxApplication().BuildServiceProvider(true);
        using ServiceProvider services = Attach();
        using ServiceProvider second = Attach();
        Assert.Null(services.GetService<ICommandTransaction>());
        Assert.Null(services.GetService<IRunStore>());
        Assert.Same(
            second.GetRequiredService<ICommandBus>(),
            services.GetRequiredService<ICommandBus>());
        Assert.Same(
            db.Services.GetRequiredService<IQueryBus>(),
            services.GetRequiredService<IQueryBus>());
        ICommandBus commands = services.GetRequiredService<ICommandBus>();
        IQueryBus queries = services.GetRequiredService<IQueryBus>();
        Run run = commands.Send<AdmitRun, Run>(Request).Require();
        Result<Run> result = commands.Send<CancelRunCommand, Run>(new("owner", run.RunId));
        Assert.Equal(new RequestError(409, "rejected"), result.Error);
        Assert.Equal("queued", queries.Get<GetRunQuery, Run>(new("owner", run.RunId))
            .Require().State);
        ApiError error = Assert.Throws<ApiError>(() => db.CancelRun("owner", run.RunId));
        Assert.Equal("rejected", error.Message);
        Assert.Equal("queued", queries.Get<GetRunQuery, Run>(new("owner", run.RunId))
            .Require().State);
    }

    /// <summary>Suspending middleware cannot leak a write past the transaction.</summary>
    [Theory]
    [InlineData(true, 200)]
    [InlineData(false, 200)]
    [InlineData(true, int.MaxValue)]
    public async Task RejectSuspendedMiddleware(bool before, int order)
    {
        var delay = new Delay(before, order);
        using ApplicationRuntime db = SqliteDatabase.Open(
            ":memory:",
            configure: services =>
                services.AddSingleton<ICommandMiddleware<CancelRunCommand, Run>>(delay));
        ICommandBus commands = db.Services.GetRequiredService<ICommandBus>();
        Run run = commands.Send<AdmitRun, Run>(Request).Require();
        var cancel = new CancelRunCommand("owner", run.RunId);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            commands.SendAsync<CancelRunCommand, Run>(cancel).WaitAsync(TimeSpan.FromSeconds(5)));
        delay.Resume.SetResult();
        if (before)
            await Assert.ThrowsAsync<InvalidOperationException>(() => delay.Pending);
        else
            await delay.Pending;
        Assert.Equal("queued", db.Services.GetRequiredService<IQueryBus>()
            .Get<GetRunQuery, Run>(new("owner", run.RunId)).Require().State);
    }

    /// <summary>A suspended projection releases the lock and fails immediately.</summary>
    [Fact]
    public async Task RejectSuspendedQuery()
    {
        var query = new PendingRead();
        using ApplicationRuntime db = SqliteDatabase.Open(
            ":memory:",
            configure: services => services.AddSingleton<IQueryHandler<ReadNumber, int>>(query));
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                db.Queries.GetAsync<ReadNumber, int>(new(1)).WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal("queued", db.Commands.Send<AdmitRun, Run>(Request).Require().State);
        }
        finally
        {
            query.Resume.SetResult(Result<int>.Success(1));
        }
    }

    private sealed class PendingRead : IQueryHandler<ReadNumber, int>
    {
        internal TaskCompletionSource<Result<int>> Resume { get; } = new();

        /// <inheritdoc />
        public Task<Result<int>> HandleAsync(ReadNumber query, CancellationToken cancellation) =>
            Resume.Task;
    }

    private sealed class Delay(bool before, int order) : ICommandMiddleware<CancelRunCommand, Run>
    {
        internal TaskCompletionSource Resume { get; } = new();
        internal Task<Result<Run>> Pending { get; private set; } = null!;
        /// <inheritdoc />
        public int Order => order;

        /// <inheritdoc />
        public Task<Result<Run>> HandleAsync(
            CancelRunCommand command,
            Func<CancelRunCommand, CancellationToken, Task<Result<Run>>> next,
            CancellationToken cancellation)
        {
            return Pending = Execute();

            async Task<Result<Run>> Execute()
            {
                if (before)
                    await Resume.Task;
                Result<Run> result = await next(command, cancellation);
                if (!before)
                    await Resume.Task;
                return result;
            }
        }
    }

    private sealed class RejectCancellation : ICommandMiddleware<CancelRunCommand, Run>
    {
        /// <inheritdoc />
        public int Order => 200;

        /// <inheritdoc />
        public async Task<Result<Run>> HandleAsync(
            CancelRunCommand command,
            Func<CancelRunCommand, CancellationToken, Task<Result<Run>>> next,
            CancellationToken cancellation)
        {
            Assert.Equal("cancelled", (await next(command, cancellation)).Require().State);
            return Result<Run>.Failure(new RequestError(409, "rejected"));
        }
    }

    /// <summary>All ledger requests have exactly one constructible handler.</summary>
    [Fact]
    public void LedgerRequestsResolveOnce()
    {
        using ApplicationRuntime db = Open(new Probe());
        IServiceProvider services = db.Services;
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
                AssertHandler(request, contract, scope, admin);
            }
        }
    }

    private static void AssertHandler(
        Type request,
        Type contract,
        IServiceScope scope,
        IServiceScope admin)
    {
        Type definition = contract.GetGenericTypeDefinition();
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
        if (request.Namespace != typeof(AdministrationServices).Namespace)
        {
            string suffix = definition == typeof(ICommand<>) ? ".Commands" : ".Queries";
            Assert.EndsWith(suffix, request.Namespace, StringComparison.Ordinal);
        }
        Assert.Equal(request.Namespace, instance.GetType().Namespace);
    }

    /// <summary>Production projects must communicate through their public contracts.</summary>
    [Fact]
    public void ProductionBoundaries()
    {
        Type[] layers =
        [
            typeof(AdmitRun), typeof(Orux.Domain.Runs.Run), typeof(Run),
            typeof(SqliteWriteContext), typeof(HostApplication),
        ];
        foreach (Type layer in layers)
        {
            object[] friends = layer.Assembly.GetCustomAttributes(
                typeof(System.Runtime.CompilerServices.InternalsVisibleToAttribute),
                false);
            foreach (System.Runtime.CompilerServices.InternalsVisibleToAttribute friend in friends)
                Assert.Equal("Orux.Tests", friend.AssemblyName);
        }
        string[] adapters =
        [
            "Orux.Hosting", "Orux.Persistence.Sqlite", "Orux.Tools",
            "Dapper", "Microsoft.Data.Sqlite",
        ];
        Assert.DoesNotContain(
            typeof(AdmitRun).Assembly.GetReferencedAssemblies(),
            reference => adapters.Contains(reference.Name));
    }

    /// <summary>Queries may request readers but must not acquire a mutable store.</summary>
    [Fact]
    public void QueryHandlersUseReaders()
    {
        foreach (Type type in typeof(AdmitRun).Assembly.GetTypes().Where(IsHandler))
        {
            if (!type.GetInterfaces().Any(i => i.IsGenericType
                && i.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)))
                continue;
            IEnumerable<Type> parameters = type.GetConstructors()
                .SelectMany(c => c.GetParameters()).Select(p => p.ParameterType);
            Assert.DoesNotContain(
                parameters,
                t => t == typeof(IRunStore) || t == typeof(IEventSink) ||
                    t.Namespace == typeof(IConversationStore).Namespace &&
                    t.Name.EndsWith("Store", StringComparison.Ordinal));
        }
    }

    /// <summary>Handlers cannot request other handlers, buses or transactions.</summary>
    [Fact]
    public void HandlersRemainIndependent()
    {
        Type[] forbidden =
        [
            typeof(ICommandBus), typeof(IQueryBus), typeof(IServiceProvider),
            typeof(IServiceScopeFactory), typeof(IUnitOfWork),
            typeof(ICommandTransaction), typeof(IEventHandler),
            typeof(ICommandHandler<,>), typeof(IQueryHandler<,>), typeof(IEventHandler<>),
            typeof(ICommand<>), typeof(ApplicationRuntime),
        ];
        bool Forbidden(Type type) => forbidden.Contains(type)
            || type.IsGenericType && (forbidden.Contains(type.GetGenericTypeDefinition())
                || type.GenericTypeArguments.Any(Forbidden));
        Assert.DoesNotContain(typeof(SqliteWriteContext).Assembly.GetTypes(), IsHandler);
        Assert.DoesNotContain(typeof(HostApplication).Assembly.GetTypes(), IsHandler);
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

    private static ApplicationRuntime Open(Probe probe) =>
        SqliteDatabase.Open(
            ":memory:",
            configure: registrations =>
            {
                registrations.AddSingleton(probe);
                registrations.AddKeyedScoped<IEventHandler, Observe>(
                    typeof(Notification<RunAdmitted>));
                registrations.AddKeyedScoped<IEventHandler, Follow>(typeof(Notification<Followup>));
            });

    private sealed record ReadNumber(int Number) : IQuery<int>;

    private sealed class ReadNumberHandler : ISyncQueryHandler<ReadNumber, int>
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

    private sealed class Observe(Probe probe, IEventSink events) : ISyncEventHandler<RunAdmitted>
    {
        /// <inheritdoc />
        public Result<Unit> Handle(RunAdmitted item, CancellationToken cancellation)
        {
            probe.Count++;
            if (probe.Mode == "cycle")
                events.Raise(item);
            else
                events.Raise(new Followup());
            if (probe.Mode == "throw")
                throw new InvalidOperationException();
            if (probe.Mode == "cancel")
                probe.Cancel!();
            return probe.Mode == "reject"
                ? Result<Unit>.Failure(new RequestError(409, "rejected"))
                : Result<Unit>.Success(default);
        }
    }

    private sealed class Follow(Probe probe) : ISyncEventHandler<Followup>
    {
        /// <inheritdoc />
        public Result<Unit> Handle(Followup item, CancellationToken cancellation)
        {
            probe.Followups++;
            return Result<Unit>.Success(default);
        }
    }
}
