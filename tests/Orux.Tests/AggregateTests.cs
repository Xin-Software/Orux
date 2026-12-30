using Xin.Libs.Results;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Orux.Application;
using Orux.Domain;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Checks aggregate rules and the read and write boundaries.</summary>
public sealed class AggregateTests
{
    /// <summary>Protects source identity and distinguishes ordinary edits from upgrades.</summary>
    [Fact]
    public void DocumentVersions()
    {
        var original = new Document("d", "r", "kind", true, 2, 3);
        Assert.Null(original.Revise("other", "kind", true, 2, 3, false));
        Assert.Null(original.Revise("r", "kind", false, 2, 3, false));
        Assert.Null(original.Revise("r", "kind", true, 3, 3, false));
        Assert.Null(original.Revise("r", "kind", true, 2, 3, true));
        Assert.Null(original.Revise("r", "kind", true, 3, 2, true));
        Assert.Equal(4, original.Revise("r", "kind", true, 3, 3, true)?.Revision);
        Assert.False(Document.ValidLinks("d", [("supports", "d")]));
        Assert.False(Document.ValidLinks("d", [("supports", "x"), ("supports", "x")]));
    }

    /// <summary>Retains a tombstone after deletion and rejects a stale edit.</summary>
    [Fact]
    public void ForgottenRevision()
    {
        var note = new MemoryNote("run", 1, true);
        MemoryNote forgotten = Assert.IsType<MemoryNote>(note.Forget(1));
        Assert.False(forgotten.Visible);
        Assert.Null(forgotten.Edit(1, "stale"));
        Assert.Null(forgotten.Forget(2));
        Assert.Equal(3, forgotten.Edit(2, "new")?.Revision);
    }

    /// <summary>Prevents a child from gaining authority or a longer lifetime.</summary>
    [Fact]
    public void GrantBounds()
    {
        var parent = new AccessGrant("parent", 60, true, 1, 5, "v1", [("read", "a")]);
        AccessGrant child = parent with { Id = "child", Remaining = 1 };
        Assert.True(parent.CanDelegate(child));
        Assert.True(parent.Allows("read", "a"));
        Assert.False(parent.Allows("write", "a"));
        Assert.False((parent with { Remaining = 0 }).CanCharge);
        Assert.Equal(60, parent.CredentialExpiry(30));
        Assert.Equal(90, (parent with { Expires = 200 }).CredentialExpiry(30));
        Assert.False(parent.CanDelegate(child with { Remaining = 6 }));
        Assert.False(parent.CanDelegate(child with { Expires = 61 }));
        Assert.False(parent.CanDelegate(child with { Scopes = [("read", "b")] }));
        Assert.False(parent.CanDelegate(child with { BrainVersion = "v2" }));
    }

    /// <summary>Retains the first failure across multiple writes.</summary>
    [Fact]
    public void MergeConflict()
    {
        var merge = new ContextMerge("root");
        Assert.Throws<InvalidDataException>(() => merge.Include("other", null, null, null));
        Assert.True(merge.Include("root", null, null, null));
        merge.Apply("a", "x", 1, true, true);
        merge.Apply("b", "x", 2, true, true);
        merge.Apply("c", "y", 3, false, false);
        Assert.Equal("Conflicting writes to x in b and a", merge.Error);
    }

    /// <summary>Includes held tokens and prices before admitting work.</summary>
    [Fact]
    public void Reservations()
    {
        var balance = new Balance(0, 30, 10, 30, 10, 0, 0, 0, 0, 0, 0);
        Assert.False(balance.AllowsNewWork(40, null));
        Assert.True(balance.AllowsNewWork(41, null));
        Assert.Equal(5, balance.Available(50, null, 5, 20, 0, 0));
        Assert.Equal(4, balance.Available(null, 0.000000060m, 4, 20, 2, 3));
    }

    /// <summary>Stops on uncertainty or the third failure.</summary>
    [Fact]
    public void FailureThreshold()
    {
        BrainHealth start = BrainHealth.Activated;
        Assert.False(start.Reject(true).Enabled);
        BrainHealth second = start.Reject(false).Reject(false);
        Assert.True(second.Enabled);
        Assert.False(second.Reject(false).Enabled);
    }

    /// <summary>Verifies all query constructors against persistence writer interfaces.</summary>
    [Fact]
    public void QueriesCannotRequestWriters()
    {
        Type[] handlers = typeof(AdmitRun).Assembly.GetTypes().Where(type => type.IsClass &&
            type.GetInterfaces().Any(i => i.IsGenericType
                && i.GetGenericTypeDefinition() == typeof(IQueryHandler<,>))).ToArray();
        Assert.NotEmpty(handlers);
        foreach (Type handler in handlers)
            Assert.Contains(handler.GetInterfaces(), i => i.IsGenericType
                && i.GetGenericTypeDefinition() == typeof(ISyncQueryHandler<,>));

        Type[] services =
        [
            typeof(ILedgerSynchronization), typeof(IStorageStatistics), typeof(IProjectionScope),
                typeof(Catalog),
            typeof(TimeProvider), typeof(ExecutionLimits), typeof(EvidencePolicy),
        ];
        var pending = new Stack<Type>(handlers);
        var checkedTypes = new HashSet<Type>();
        while (pending.TryPop(out Type? handler))
        {
            if (!checkedTypes.Add(handler))
                continue;
            foreach (ParameterInfo parameter in handler.GetConstructors()
                .SelectMany(c => c.GetParameters()))
            {
                Type type = parameter.ParameterType;
                bool reader = IsReader(type);
                Assert.True(
                    reader || services.Contains(type),
                    $"{handler.Name} requests {type.Name}");
                if (reader && type.IsClass)
                    pending.Push(type);
            }
        }
    }

    private static bool IsReader(Type type) =>
        type.Name.EndsWith("Reader", StringComparison.Ordinal)
        || type == typeof(ActivationContext) || type == typeof(ReflectionEvidence)
        || type == typeof(ExecutionRecovery);

    /// <summary>Releases nested reads on failure and permits the next write.</summary>
    [Fact]
    public void ProjectionsRejectWrites()
    {
        using ApplicationRuntime db = SqliteDatabase.Open(":memory:");
        IServiceProvider services = db.Services;
        IProjectionScope reads = services.GetRequiredService<IProjectionScope>();
        ICommandTransaction writes = services.GetRequiredService<ICommandTransaction>();
        Result<int> Write() => writes.ExecuteCommand(() => Result<int>.Success(1), default, false);
        Assert.Throws<InvalidOperationException>(() => reads.Read(() => reads.Read(Write)));
        Assert.True(Write().IsSuccess);
    }

    /// <summary>Reads join the outer write. A second write cannot own it.</summary>
    [Fact]
    public void ReadsJoinTransaction()
    {
        using ApplicationRuntime db = SqliteDatabase.Open(":memory:");
        ICommandTransaction writes = db.Services.GetRequiredService<ICommandTransaction>();
        Result<int> Nested() => writes.ExecuteCommand(() => Result<int>.Success(1), default, false);
        Result<int> result = writes.ExecuteCommand(
            () =>
            {
                Assert.Throws<InvalidOperationException>(() => Nested());
                Assert.Null(db.Admission.Prior("owner", "unknown", "fingerprint"));
                return Result<int>.Success(2);
            },
            default,
            false);
        Assert.Equal(2, result.Require());
    }

    /// <summary>Checks that each reader uses the store for the current connection.</summary>
    [Fact]
    public void ReadersShareTheLedger()
    {
        using ApplicationRuntime db = SqliteDatabase.Open(":memory:");
        IServiceProvider services = db.Services;
        ICommandTransaction storage = services.GetRequiredService<ICommandTransaction>();
        Assert.Same(storage, services.GetRequiredService<ICommitActions>());
        Assert.Same(storage, services.GetRequiredService<IProjectionScope>());
        Assert.Same(storage, services.GetRequiredService<ITransactionPreview>());
        Assert.Same(storage, services.GetRequiredService<ILedgerSynchronization>());
        foreach (Type type in typeof(IMemoryStore).Assembly.GetTypes())
        {
            if (!type.IsInterface || type.Namespace != typeof(IMemoryStore).Namespace
                || !type.Name.EndsWith("Store", StringComparison.Ordinal))
                continue;
            object service = services.GetRequiredService(type);
            foreach (Type reader in type.GetInterfaces())
                Assert.Same(service, services.GetRequiredService(reader));
        }
        Assert.NotEqual(typeof(Catalog).Assembly, storage.GetType().Assembly);
    }

    /// <summary>Limits automatic retries and rejects replay after a durable effect.</summary>
    [Fact]
    public void DiscoveryRetries()
    {
        var item = new DiscoveryWork("id", "run", "running", 0, 1, 0, "last", null, false);
        DiscoveryWork first = item.Complete("failed", "failure", null, 0, 100);
        Assert.Equal("pending", first.State);
        Assert.Equal(130, first.Due);
        Assert.Equal(1, first.Failures);
        Assert.Null(first.Retry(101));
        DiscoveryWork third = (item with { Failures = 2 }).Complete("failed", null, null, 0, 100);
        Assert.Equal("failed", third.State);
        Assert.Equal(0, third.Retry(200)?.Failures);
        DiscoveryWork applied = (item with { HasEffects = true })
            .Complete("failed", null, null, 0, 100);
        Assert.Equal("failed", applied.State);
        Assert.Null(applied.Retry(200));
        Assert.Null(item.Discard());
        Assert.Equal("discarded", applied.Discard()?.State);
    }

    /// <summary>Distinguishes a new checkpoint from an operating allowance wait.</summary>
    [Fact]
    public void DiscoveryWaits()
    {
        var item = new DiscoveryWork("id", "run", "running", 1, 4, 0, "last", null, false);
        DiscoveryWork held = item.Complete("capacity", "limit", null, 300, 100);
        Assert.Equal(300, held.Due);
        Assert.Equal(5, held.Step);
        Assert.Equal(1, held.Failures);
        Assert.Equal("last", held.Checkpoint);
        DiscoveryWork deferred = item.Complete("deferred", "next", 200, 300, 100);
        Assert.Equal(200, deferred.Due);
        Assert.Equal(5, deferred.Step);
        Assert.Equal(0, deferred.Failures);
        Assert.Equal("next", deferred.Checkpoint);
    }

    /// <summary>Preserves unrelated policy settings across changes.</summary>
    [Fact]
    public void DiscoveryControl()
    {
        var policy = new DiscoveryPolicy(24, "agent", false);
        Assert.Equal(policy with { Paused = true }, policy.Change("pause", 0));
        Assert.Equal(policy with { Hourly = -1 }, policy.Change("unthrottle", 0));
        Assert.Null(policy.Change("budget", 1001));
        Assert.Null(policy.Change("budget", -1));
        Assert.Null(policy.Change("unknown", 0));
    }

    /// <summary>Disallows premature delivery and duplicate evaluation.</summary>
    [Fact]
    public void CommitmentTransitions()
    {
        var item = new CommitmentStatus("id", "thread", "open", true, true, false, false);
        Assert.Null(item.Deliver("thread", "open", "event"));
        Assert.False(item.CanEvaluate);
        CommitmentStatus ready = item with { State = "queued", Observed = true };
        Assert.True(ready.CanEvaluate);
        Assert.False((ready with { Evaluated = true }).CanEvaluate);
        Assert.False((ready with { State = "released" }).CanEvaluate);
        Assert.Null(ready.Deliver("other", "queued", "event"));
        Assert.Null(ready.Deliver("thread", "open", "event"));
        Assert.Equal(
            new CommitmentDelivery("id", "queued", "reviewed", null),
            ready.Deliver("thread", "queued", "event"));
        Assert.Equal("event", (ready with { Expectation = false })
            .Deliver("thread", "queued", "event")?.Event);
    }

    /// <summary>Forbids changing a branch parent and releasing busy checkouts.</summary>
    [Fact]
    public void SessionOwnership()
    {
        var branch = new SessionContext("child", "parent", null);
        Assert.Throws<InvalidDataException>(() => branch.NeedsSnapshot("other", true));
        Assert.False(branch.NeedsSnapshot("parent", false));
        Assert.True(branch.NeedsSnapshot("parent", true));
        Assert.True(Checkout.RequiresOwnership("suspended", true, true));
        Assert.True(Checkout.RequiresOwnership("suspended", false, false));
        Assert.False(Checkout.RequiresOwnership("suspended", true, false));
        Assert.True(Checkout.RequiresOwnership("uncertain", true, false));
    }

    /// <summary>Prevents clock rollback from reopening a settled accounting period.</summary>
    [Fact]
    public void WeeklyBoundary()
    {
        var monday = new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.Zero);
        long start = monday.ToUnixTimeSeconds();
        Assert.Equal(start, Balance.CurrentPeriod(monday.AddSeconds(-1), start));
        Assert.Equal(start, Balance.CurrentPeriod(monday.AddDays(6), null));
        Assert.Equal(start + 604800, Balance.CurrentPeriod(monday.AddDays(7), start));
    }

    /// <summary>Rejects untyped scalar results on application persistence ports.</summary>
    [Fact]
    public void StoreResultsAreTyped()
    {
        Type marker = typeof(IMemoryStore);
        foreach (Type port in marker.Assembly.GetTypes()
            .Where(type => type.IsInterface && type.Namespace == marker.Namespace))
            foreach (MethodInfo method in port.GetMethods().Where(method => !method.IsSpecialName))
                Assert.NotEqual(typeof(object), method.ReturnType);
    }

    /// <summary>Accepts exact replays and rejects changed or competing workflow replies.</summary>
    [Fact]
    public void TerminalReply()
    {
        var reply = new WorkflowReply("run", "visit", null);
        reply.ValidateReplay(new WorkflowReply("run", "visit", null));
        Assert.Throws<InvalidDataException>(() =>
            reply.ValidateReplay(reply with { Visit = "other" }));
        Assert.Throws<InvalidDataException>(() =>
            reply.ValidateReplay(reply with { Outcome = "changed" }));
    }
}
