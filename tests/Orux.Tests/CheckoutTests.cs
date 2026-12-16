using System.Text.Json;
using Microsoft.Data.Sqlite;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Checks session ownership across publication, cancellation and recovery.</summary>
public sealed class CheckoutTests : IDisposable
{
    private readonly DirectoryInfo dir = Directory.CreateTempSubdirectory();
    private readonly Catalog catalog = new();
    private RunStore store;

    private RunStore Open() => new(Path.Combine(dir.FullName, "db"), catalog: catalog);

    /// <summary>Registers two environments that share one workspace.</summary>
    public CheckoutTests()
    {
        catalog.AddResource(new("workspace", "code", 1, "rev", ""));
        foreach (string id in new[] { "a", "b" })
            catalog.AddResource(
                new("environment", id, 1, "rev", "")
                {
                    Capabilities = new EnvironmentPolicy("mxc", "code", "write"),
                }
            );
        store = Open();
    }

    /// <summary>Removes the temporary store.</summary>
    public void Dispose()
    {
        store.Dispose();
        dir.Delete(true);
    }

    private Run Queue(RunSession s, string workflow = "echo")
    {
        string id = Guid.NewGuid().ToString();
        return store.Admit(
            "o",
            new(workflow, catalog.Version(workflow), "hello", id, s.SessionId, id)
        );
    }

    /// <summary>Only a verified rejection can release queued work without a retry.</summary>
    [Theory]
    [InlineData("provider_access_denied", true)]
    [InlineData("usage_uncertain", false)]
    [InlineData("provider_timeout", false)]
    public void ResolveProviderDenial(string reason, bool eligible)
    {
        RunSession session = store.CreateSession("o", "echo");
        Queue(session);
        Run run = store.Next()!.Value.Run;
        string attempt = store.Reserve(run.RunId, 100, 100);
        Assert.False(store.Settle(run.RunId, attempt, null, null));
        store.Accounting.SetReason(run.RunId, reason);
        store.Observe(run, "uncertain");
        store.Release(run.RunId);
        Run next = Queue(session);
        Assert.Null(store.Next());
        string id = session.SessionId;
        Assert.Equal(eligible ? run.RunId : null, store.SessionDetails("o", id).DeniedRunId);
        Assert.Throws<ApiError>(() => store.ResolveDenial("other", id, run.RunId));
        Assert.Throws<ApiError>(() => store.ResolveDenial("o", id, next.RunId));
        if (!eligible)
        {
            Assert.Throws<ApiError>(() => store.ResolveDenial("o", id, run.RunId));
            Assert.True(store.Get("o", run.RunId).Checkout!.Held);
            return;
        }
        Run resolved = store.ResolveDenial("o", id, run.RunId);
        Assert.Equal("failed", resolved.State);
        Assert.False(resolved.Checkout!.Held);
        Assert.False(store.HasOpenAttempt(run.RunId));
        Assert.Equal(next.RunId, store.Next()!.Value.Run.RunId);
        Assert.Throws<ApiError>(() => store.ResolveDenial("o", id, run.RunId));
    }

    /// <summary>Run-level denial evidence cannot settle other operations.</summary>
    [Theory]
    [InlineData("external")]
    [InlineData("tool")]
    [InlineData("model")]
    public void DenialWithOtherOperationsRemainsBlocked(string operation)
    {
        RunSession session = store.CreateSession("o", "echo");
        Queue(session);
        Run run = store.Next()!.Value.Run;
        string id = run.RunId;
        if (operation == "external")
            store.CreateExternalIntent(id, "revision");
        else if (operation == "tool")
            store.LocalIntent(id, store.BeginLocalCall(id, "shell"));
        else
            Assert.True(store.Settle(id, store.Reserve(id, 100, 100), 10, 10));
        Assert.False(store.Settle(id, store.Reserve(id, 100, 100), null, null));
        store.Accounting.SetReason(id, "provider_access_denied");
        store.Observe(run, "uncertain");
        store.Release(id);
        Assert.Null(store.SessionDetails("o", session.SessionId).DeniedRunId);
        Assert.Throws<ApiError>(() => store.ResolveDenial("o", session.SessionId, id));
        Assert.True(store.Get("o", id).Checkout!.Held);
    }

    /// <summary>Checks atomic rollback and recovery of session changes.</summary>
    [Fact]
    public void ReleaseAndContextPublicationRollbackTogetherAndRetryOnce()
    {
        RunSession session = store.CreateSession("o", "echo");
        Run waiting = Queue(session);
        Run run = store.Next()!.Value.Run;
        store.StageCheckpoint(run.RunId, "agent", "binding", "before");
        store.WaitQuestions(run, [], quiescent: true);
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection(
            new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
            {
                DataSource = Path.Combine(dir.FullName, "db"),
                Pooling = false,
            }.ToString()
        );
        connection.Open();
        using SqliteCommand sql = connection.CreateCommand();
        sql.CommandText = """
            CREATE TRIGGER release_fault BEFORE UPDATE OF holder ON checkouts
            WHEN new.holder IS NULL BEGIN SELECT RAISE(ABORT,'release fault'); END
            """;
        sql.ExecuteNonQuery();
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Release(run.RunId));
        Assert.Equal(0, store.Session("o", session.SessionId).Revision);
        Assert.True(store.Get("o", waiting.RunId).Checkout!.Held);
        sql.CommandText = "DROP TRIGGER release_fault";
        sql.ExecuteNonQuery();
        store.Dispose();
        store = Open();
        Assert.Equal(1, store.Session("o", session.SessionId).Revision);
        Assert.False(store.Get("o", waiting.RunId).Checkout!.Held);
        Queue(session);
        Run other = store.Next()!.Value.Run;
        Assert.Equal("before", store.Checkpoint(other.RunId, "agent", "binding"));
        store.StageCheckpoint(other.RunId, "agent", "binding", "newer");
        store.Observe(other, "completed", "ok");
        store.Release(other.RunId);
        store.ResumeOperation(waiting.RunId);
        Run resumed = store.Next()!.Value.Run;
        Assert.Equal("newer", store.Checkpoint(resumed.RunId, "agent", "binding"));
        store.Observe(resumed, "cancelled");
        store.Release(resumed.RunId);
        Queue(session);
        Run last = store.Next()!.Value.Run;
        Assert.Equal("newer", store.Checkpoint(last.RunId, "agent", "binding"));
    }

    /// <summary>Checks publication and retention of referenced revisions.</summary>
    [Fact]
    public void CompletionPublishesOnceAndReclaimsOnlyUnreferencedRevisions()
    {
        RunSession session = store.CreateSession("o", "echo");
        string path = Path.Combine(dir.FullName, "db");
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection(
            $"Data Source={path};Pooling=False"
        );
        connection.Open();
        using SqliteCommand sql = connection.CreateCommand();
        long Count(string table)
        {
            sql.CommandText = $"SELECT COUNT(*) FROM {table}";
            return (long)sql.ExecuteScalar()!;
        }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 1; i <= 20; i++)
        {
            Queue(session);
            Run run = store.Next()!.Value.Run;
            for (int update = 0; update < 5; update++)
                store.StageCheckpoint(
                    run.RunId,
                    "agent",
                    "model",
                    new string('a', 48000) + i + "/" + update
                );
            Assert.InRange(Count("revisions"), 1, 2);
            store.Observe(run, "completed", "ok");
            Assert.Equal(i, store.Session("o", session.SessionId).Revision);
            Assert.True(store.Get("o", run.RunId).Checkout!.Held);
            if (i == 10)
            {
                store.Dispose();
                store = Open();
            }
            else
                store.Release(run.RunId);
            Assert.Equal(i, store.Session("o", session.SessionId).Revision);
            Assert.Equal(1, Count("contexts"));
            Assert.Equal(1, Count("context_values"));
            Assert.Equal(1, Count("revisions"));
            Assert.Equal(0, Count("reconciled"));
        }
        Console.WriteLine(
            $"20 roots with 100 48k checkpoint writes took {watch.ElapsedMilliseconds} ms, "
                + $"db {new FileInfo(path).Length}, WAL {new FileInfo(path + "-wal").Length}"
        );
    }

    /// <summary>Checks that cancellation waits only for the affected session.</summary>
    [Fact]
    public void CancellationDispatchWaitsForOperationSettlementWithoutBlockingOtherSessions()
    {
        var registry = new ActiveRunRegistry();
        store.Dispose();
        store = new RunStore(Path.Combine(dir.FullName, "db"), catalog: catalog, active: registry);
        RunSession session = store.CreateSession("o", "echo");
        Queue(session);
        Run run = store.Next()!.Value.Run;
        using (
            ActiveRunRegistry.Lease operation =
                registry.RegisterOperation(run.RunId, "worker", CancellationToken.None)
        )
        {
            store.WaitQuestions(run, [], quiescent: false);
            store.Release(run.RunId);
            store.Cancel("o", run.RunId);
            Assert.True(operation.Token.IsCancellationRequested);
            Assert.True(Queue(session).Checkout!.Waiting);
            Assert.Null(store.Next());
            Run independent = Queue(store.CreateSession("o", "echo"));
            Assert.Equal(independent.RunId, store.Next()!.Value.Run.RunId);
        }
        Run cancellation = store.Next()!.Value.Run;
        Assert.Equal(run.RunId, cancellation.RunId);
        Assert.Equal("cancelling", cancellation.State);
        store.Observe(cancellation, store.CancellationOutcome(run.RunId));
        store.Release(run.RunId);
        Assert.Equal("cancelled", store.Get("o", run.RunId).State);
        Assert.NotNull(store.Next());
    }

    /// <summary>Checks when a suspended run can release its resources.</summary>
    [Theory]
    [InlineData("a")]
    [InlineData("b")]
    public void SharedResourcesReleaseOnlyForQuietSuspension(string environment)
    {
        RunSession session = store.CreateSession("o", "echo", environmentId: "a");
        Run first = Queue(session);
        Run active = store.Next()!.Value.Run;
        Run shared = Queue(store.CreateSession("o", "echo", environmentId: environment));
        Run concurrent = store.Next()!.Value.Run;
        Assert.Equal(shared.RunId, concurrent.RunId);
        store.Observe(concurrent, "completed", "ok");
        store.Release(shared.RunId);
        Run second = Queue(session);
        Assert.True(second.Checkout!.Waiting);
        Assert.Null(store.Next());
        store.WaitQuestions(active, [], quiescent: false);
        store.Release(active.RunId);
        Assert.Null(store.Next());
        store.ResumeOperation(active.RunId);
        active = store.Next()!.Value.Run;
        store.WaitQuestions(active, [], quiescent: true);
        store.Release(active.RunId);
        Run other = store.Next()!.Value.Run;
        Assert.Equal(second.RunId, other.RunId);
        store.ResumeOperation(first.RunId);
        Assert.Null(store.Next());
        store.Observe(other, "completed", "ok");
        store.Release(other.RunId);
        store.Dispose();
        store = Open();
        active = store.Next()!.Value.Run;
        Assert.Equal(first.RunId, active.RunId);
        Assert.True(store.SelectedEnvironment(active.RunId).PotentiallyModified);
        store.StageCheckpoint(active.RunId, "agent", "profile", "private");
        store.Observe(active, "completed", "ok");
        store.Release(active.RunId);
        Run review = Queue(session, "confirm");
        Assert.Equal(review.RunId, store.Next()!.Value.Run.RunId);
        Assert.Null(store.Checkpoint(review.RunId, "agent", "profile"));
        Assert.Null(store.Checkpoint(review.RunId, "agent", "other-profile"));
    }

    /// <summary>Checks the child write boundary on an inherited checkout.</summary>
    [Fact]
    public void ChildInheritsOwnershipButCannotWriteThroughItsParentsGrant()
    {
        JsonElement text =
            System.Text.Json.JsonSerializer.SerializeToElement(new { type = "string" });
        var review = new CallableWorkflow(
            "review",
            "echo",
            "orux-echo-v2",
            "Review",
            new("schema", Contract: text),
            ["environment/a", "workspace/code"],
            [new("done", "Done", text)]
        );
        catalog.RegisterCallable(review);
        RunSession session = store.CreateSession("o", "echo", environmentId: "a");
        Queue(session);
        Run parent = store.Next()!.Value.Run;
        Assert.True(store.SelectedEnvironment(parent.RunId).Write);
        store.BeginCalls(
            parent.RunId,
            "visit",
            "bookmark",
            [new("call", review.Binding, "\"review\"")]
        );
        store.WaitQuestions(parent, ["visit"], quiescent: true);
        store.Release(parent.RunId);
        Run competing = Queue(session);
        Run child = store.Next()!.Value.Run;
        Assert.True(store.IsChild(child.RunId));
        Assert.False(store.SelectedEnvironment(child.RunId).Write);
        Assert.Throws<InvalidOperationException>(() => store.SelectedWorkspace(child.RunId, true));
        Assert.True(store.Get("o", competing.RunId).Checkout!.Waiting);
        Assert.Null(store.Next());
    }

    /// <summary>Checks that reconciliation lets the next session run start.</summary>
    [Theory]
    [InlineData("failed")]
    [InlineData("cancelled")]
    public void OperatorReconciliationReleasesAnIdleCheckout(string outcome)
    {
        RunSession session = store.CreateSession("o", "echo", environmentId: "a");
        Queue(session);
        Run run = store.Next()!.Value.Run;
        store.Observe(run, "uncertain");
        store.Release(run.RunId);
        Run pending = Queue(session);
        Assert.Null(store.Next());
        store.Observe(store.Get("o", run.RunId), outcome);
        Assert.Equal(pending.RunId, store.Next()!.Value.Run.RunId);
    }

    /// <summary>Checks that unresolved effects block reuse after a restart.</summary>
    [Fact]
    public void UnsettledIntentRetainsCheckoutAcrossRestart()
    {
        RunSession s = store.CreateSession("o", "echo", environmentId: "a");
        Queue(s);
        Run run = store.Next()!.Value.Run;
        string call = store.BeginLocalCall(run.RunId, "shell");
        store.LocalIntent(run.RunId, call);
        store.Observe(run, "uncertain");
        store.Release(run.RunId);
        store.Dispose();
        store = Open();
        Run pending = Queue(s);
        Assert.Null(store.Next());
        Assert.Equal("cancelled", store.Cancel("o", pending.RunId).State);
    }
}
