using Orux.Application.Workflows.Commands;
using Orux.Application.Workflows.Queries;
using Microsoft.Extensions.DependencyInjection;
using Orux.Application;
using Orux.Domain;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Tests SQLite workflow state, accounting, and recovery.</summary>
public sealed class StoreTests : IDisposable
{
    private readonly DirectoryInfo dir = Directory.CreateTempSubdirectory();
    private readonly ApplicationRuntime store;
    private static List<Decision> Decisions(ApplicationRuntime database) =>
        database.Queries.Get<InteractionsQuery, List<Decision>>(
            new("owner", null, null)).Require();

    /// <summary>Creates an isolated SQLite store for the test.</summary>
    public StoreTests() => store = SqliteDatabase.Open(Path.Combine(dir.FullName, "store.db"));
    /// <inheritdoc/>
    public void Dispose()
    {
        store.Dispose();
        dir.Delete(true);
    }

    private Run Admit(
        string key = "test") => store.Admit(
        "owner",
        new Submission(
        "echo",
        "orux-echo-v1",
        "hello",
        key,
        null,
        key));

    /// <summary>Exclusion withdraws the exchange and every summary that depends on it.</summary>
    [Fact]
    public void ExchangeVisibility()
    {
        string run = Admit().RunId;
        string path = Path.Combine(dir.FullName, "store.db");
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        var db = new SqliteWriteContext(connection);
        db.Execute(
            """
            INSERT INTO brain_inbox(event,thread,message,remember,created,state,run,reply)
            VALUES('seed','thread','question',0,'now','handled',@run,'answer');
            INSERT INTO dialogue_turns(seq,event,thread) VALUES(1,'seed','thread');
            """,
            new { run });
        var conversations = new SqliteConversationStore(db);
        var discovery = new SqliteDiscoveryStore(db);
        var graph = new GraphStore(db);
        graph.Save(new("m1", 1, 0, 0, false, [1], new("title", "description", "original")));
        graph.Save(new("m2", 1, 0, 0, true, [1], new("title", "description", "summary")));
        graph.AddSummary("thread", "m2");
        Assert.Equal("answer", conversations.Experience(1)?.Reply);
        Assert.Equal(1, Assert.Single(conversations.ExperienceSequences("thread", 1, 1, 2)));
        Assert.Equal(1, Assert.Single(discovery.WindowMembers(null, 1)).Seq);
        Assert.Equal("m2", graph.LatestSummary("thread")?.Id);
        Assert.Equal(2, graph.Search("title", 2, 3).Count);

        db.Execute("INSERT INTO dialogue_exclusions VALUES('seed')");
        Assert.Null(conversations.Experience(1));
        Assert.Empty(conversations.ExperienceSequences("thread", 1, 1, 2));
        Assert.Empty(discovery.WindowMembers(null, 1));
        Assert.Null(graph.Find("m1", 2));
        Assert.Null(graph.LatestSummary("thread"));
        Assert.Empty(graph.Search("title", 2, 3));
    }

    /// <summary>Only delivered ranges from the same revision can complete a read.</summary>
    [Fact]
    public void PageCoverage()
    {
        string run = Admit().RunId;
        string path = Path.Combine(dir.FullName, "store.db");
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        var db = new SqliteWriteContext(connection);
        db.Execute("INSERT INTO graph_nodes(id,revision,created) VALUES('m1',2,0)");
        var graph = new GraphStore(db);
        var node = new GraphMemory("m1", 2, 0, 0, false, [1], new("t", "d", "abcdef"));
        graph.Track(run, "head", "a", new("m1", 2, 0, 2, 6));
        graph.Track(run, "tail", "b", new("m1", 2, 4, 6, 6));
        graph.Track(run, "old", "c", new("m1", 1, 2, 4, 6));
        graph.Track(run, "middle", "d", new("m1", 2, 1, 5, 6));
        var prompt = new Dictionary<string, string> { ["head"] = "wrong" };
        graph.Present(run, prompt);
        Assert.Empty(graph.Consulted(run));
        prompt["head"] = "a";
        prompt["tail"] = "b";
        prompt["old"] = "c";
        graph.Present(run, prompt);
        Assert.Equal("m1", Assert.Single(graph.Consulted(run)));
        Assert.Empty(graph.Reads(run));
        Assert.False(graph.Present(run, node));
        graph.Present(run, new Dictionary<string, string> { ["middle"] = "d" });
        Assert.Equal(2, graph.Reads(run)["m1"]);
        Assert.False(graph.Present(run, node));
        prompt["middle"] = "d";
        graph.Present(run, prompt);
        Assert.True(graph.Present(run, node));
        Assert.False(graph.Present(run, node with { Revision = 1 }));
    }

    /// <summary>Preserves session pins and omitted label fields.</summary>
    [Fact]
    public void SessionLabelPreservesPinsAndOmittedFields()
    {
        ISessionCommands commands = store.Sessions;
        ISessionQueries queries = store.Sessions;
        RunSession session = commands.CreateSession("owner", "echo", "orux-echo-v1");
        string id = session.SessionId;
        store.Sessions.LabelSession("owner", id, "  Example  ", true);
        Assert.Empty(queries.Sessions("owner"));
        Assert.Throws<ApiError>(
            () => store.Sessions.LabelSession("owner", id, "bad\nlabel", false));
        RunSession archived = Assert.Single(store.Sessions.Sessions("owner", true));
        Assert.Equal("Example", archived.Title);
        Assert.True(archived.Draft);
        Assert.Equal(session.WorkflowVersion, archived.WorkflowVersion);
        store.Sessions.LabelSession("owner", id, null, false);
        Assert.Equal("Example", queries.Session("owner", id).Title);
        Assert.Throws<ApiError>(() => queries.Session("other", id));
    }

    /// <summary>Requires a table mapping for each application table in a fresh ledger.</summary>
    [Fact]
    public void StoresCoverTheLedgerSchema()
    {
        string path = Path.Combine(dir.FullName, "catalog.db");
        // Live environment refresh adds the execution catalog during startup.
        var catalog = new Catalog();
        catalog.Access.RefreshEnvironments = _ => { };
        using ApplicationRuntime ledger = SqliteDatabase.Open(path, catalog: catalog);
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT name FROM pragma_table_list
            WHERE schema='main' AND type IN ('table','virtual') AND name NOT GLOB 'sqlite_*'
            """;
        using SqliteDataReader reader = command.ExecuteReader();
        var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
            expected.Add(reader.GetString(0).Replace("_", ""));
        // These tables exist only on the writer's connection.
        expected.Add("Dispatching");
        expected.Add("RetiredContexts");

        string[] mappings = typeof(IMemoryStore).Assembly.GetTypes()
            .Where(type => type.IsInterface && type.Namespace == typeof(IMemoryStore).Namespace
                && type.Name.EndsWith("Store", StringComparison.Ordinal))
            .Append(typeof(Orux.Application.Exploration.IGraphStore))
            .Select(type => ledger.Services.GetRequiredService(type).GetType())
            .SelectMany(type => type.GetCustomAttributes(typeof(LedgerTableAttribute), false))
            .Cast<LedgerTableAttribute>()
            .Select(table => table.Name)
            .ToArray();
        Assert.Equal(expected.Count, mappings.Length);
        Assert.True(expected.SetEquals(mappings), string.Join(", ", expected.Except(
            mappings,
            StringComparer.OrdinalIgnoreCase)));
    }

    /// <summary>Checks empty projections, named parameters, revision conflicts and FTS.</summary>
    [Fact]
    public void MemoryIndexAndRevisionChangeTogether()
    {
        string id = Admit().RunId;
        Assert.Empty(store.Documents.SearchMemories("owner", "", null, 0).Items);
        const string text = "O'Brien keeps @owner and $1 as text";
        Assert.Equal(1, store.Documents.SaveMemory("owner", id, text, 0).Revision);
        Assert.Throws<ApiError>(() => store.Documents.SaveMemory("owner", id, "stale", 0));
        OperatorMemory row =
            Assert.Single(store.Documents.SearchMemories("owner", "keeps", id, 0).Items);
        Assert.Equal(text, row.Text);
        Assert.Equal(id, row.RunId);
        Assert.Null(row.SessionId);
        Assert.Empty(store.Documents.SearchMemories("other", "", null, 0).Items);
        Assert.Equal(2, store.Documents.ForgetMemory("owner", id, 1).Revision);
        Assert.Empty(store.Documents.SearchMemories("owner", "keeps", null, 0).Items);
        Assert.Throws<ApiError>(() => store.Documents.SaveMemory("owner", id, "stale", 1));
    }

    /// <summary>Queries see only committed workflow revisions.</summary>
    [Fact]
    public void WorkflowRolesShareThePublicationTransaction()
    {
        const string id = "draft";
        JsonElement design = JsonSerializer.SerializeToElement(new { name = id });
        WorkflowDraft initial = store.Commands.Send<SaveDraftCommand, WorkflowDraft>(
                new(id, 0, null, design)).Require();
        WorkflowDraft current = store.Commands.Send<SaveDraftCommand, WorkflowDraft>(
                new(id, initial.Revision, null, design)).Require();
        var file = new DefinitionFile(id, "v1", "{}", "draft.json");
        Assert.Throws<ApiError>(() => store.Commands.Send<PublishDraftCommand, WorkflowDraft>(
                new(file, initial)).Require());
        Assert.Null(store.Queries.Get<RevisionBodyQuery, string?>(new(file.Version)).Require());
        Assert.Empty(store.Queries.Get<FilesQuery, List<WorkflowFileReference>>(new()).Require());
        Assert.Equal(
            current.Revision,
            store.Queries.Get<DraftQuery, WorkflowDraft?>(new(id)).Require()!.Revision);
        store.Commands.Send<PublishDraftCommand, WorkflowDraft>(new(file, current)).Require();
        Assert.Equal(
            file.Body,
            store.Queries.Get<RevisionBodyQuery, string?>(new(file.Version)).Require());
        Assert.Equal(
            file.Path,
            Assert.Single(store.Queries.Get<FilesQuery, List<WorkflowFileReference>>(
                new()).Require()).Path);
    }

    /// <summary>A failure on the last branch rolls back every branch of the visit.</summary>
    [Fact]
    public void ParallelRoutingIsAtomic()
    {
        string run = Admit().RunId;
        WorkflowRoute[] routes =
        [
            new("left", "Left", "a", ["tool/a"]),
            new("right", "Right", "b", ["tool/b"])
        ];
        var row = new WorkflowRow("fork", "Fork", "Parallel", "", routes);
        store.Records.RecordActivity(run, row.Id, "visit", "activity.started", title: row.Title);
        string path = Path.Combine(dir.FullName, "store.db");
        using var connection = new SqliteConnection("Data Source=" + path);
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            CREATE TRIGGER fail_branch BEFORE INSERT ON occurrence_evidence
            WHEN NEW.port='right' BEGIN SELECT RAISE(ABORT,'fault'); END;
            """;
        command.ExecuteNonQuery();
        JsonElement output = JsonSerializer.SerializeToElement(new string('x', 4096));
        Assert.Throws<SqliteException>(
            () => store.Blocks.RouteVisit(run, "visit", row, output, routes));
        command.CommandText = "SELECT COUNT(*) FROM evidence_payloads";
        Assert.Equal(0L, command.ExecuteScalar());
        command.CommandText = "SELECT COUNT(*) FROM occurrence_evidence";
        Assert.Equal(0L, command.ExecuteScalar());
        command.CommandText = "SELECT COUNT(*) FROM resource_scopes WHERE block IN ('a','b')";
        Assert.Equal(0L, command.ExecuteScalar());
        command.CommandText = """
            SELECT title || activations || outcomes FROM activity_occurrences WHERE visit='visit'
            """;
        Assert.Equal("Fork1[]", command.ExecuteScalar());
        command.CommandText = "DROP TRIGGER fail_branch";
        command.ExecuteNonQuery();
        store.Blocks.RouteVisit(run, "visit", row, output, routes);
        command.CommandText = "SELECT outcomes FROM activity_occurrences WHERE visit='visit'";
        Assert.Equal("""["left","right"]""", command.ExecuteScalar());
    }

    /// <summary>A stale dispatcher cannot replace a newer suspended state.</summary>
    [Fact]
    public void CheckpointsRequireTheCurrentRevision()
    {
        string run = Admit().RunId;
        ICheckpoints checkpoints = store.Checkpoints;
        Assert.Null(checkpoints.Read(run));
        checkpoints.Save(run, 0, "1");
        Assert.Throws<InvalidDataException>(() => checkpoints.Save(run, 0, "2", observed: true));
        Assert.Null(store.Records.Execution("owner", run).NativeCheckpointObservedAt);
        checkpoints.Save(run, 1, "3", observed: true);
        Assert.NotNull(store.Records.Execution("owner", run).NativeCheckpointObservedAt);
        Assert.Throws<InvalidDataException>(() => checkpoints.Save(run, 1, "4"));
        Assert.Equal("3", checkpoints.Read(run));
    }

    /// <summary>Only a new completion may wake a waiting dispatcher.</summary>
    [Fact]
    public void OperationReceiptsPreserveTheFirstResult()
    {
        Admit();
        Run run = store.Commands.Next()!.Value.Run;
        ICheckpoints checkpoints = store.Checkpoints;
        checkpoints.Complete(run.RunId, "first", "1");
        Assert.Equal("running", store.GetRun("owner", run.RunId).State);
        store.Blocks.WaitQuestions(run, []);
        checkpoints.Complete(run.RunId, "first", "2");
        Assert.Equal("1", checkpoints.Receipt(run.RunId, "first"));
        Assert.Equal("suspended", store.GetRun("owner", run.RunId).State);
        checkpoints.Complete(run.RunId, "second", "3");
        Assert.Equal("resuming", store.GetRun("owner", run.RunId).State);
    }

    /// <summary>One faulty observer cannot undo or interrupt cancellation.</summary>
    [Fact]
    public void CancellationSurvivesObserverFailure()
    {
        var active = new ActiveRunRegistry();
        using ApplicationRuntime ledger =
            SqliteDatabase.Open(Path.Combine(dir.FullName, "cancel.db"), active: active);
        Run run = ledger.Admit("owner", new("echo", "orux-echo-v1", "hello", "k", null, "k"));
        ledger.Commands.Next();
        using ActiveRunRegistry.Lease first = active.RegisterOperation(run.RunId, "first", default);
        using ActiveRunRegistry.Lease other = active.RegisterOperation(run.RunId, "next", default);
        using CancellationTokenRegistration callback = first.Token.Register(
            () => throw new InvalidOperationException());
        Assert.Equal("cancelling", ledger.CancelRun("owner", run.RunId).State);
        Assert.True(other.Token.IsCancellationRequested);
        Assert.Equal("cancelling", ledger.GetRun("owner", run.RunId).State);
    }

    /// <summary>Checks approval isolation across operations of one occurrence.</summary>
    [Fact]
    public void RepeatedToolApprovalsBelongToDistinctOperationsOfOneOccurrence()
    {
        Run run = Admit();
        run = store.Commands.Next()!.Value.Run;
        JsonElement schema = JsonSerializer.Deserialize<JsonElement>("{\"type\":\"object\"}");
        var tool = new Resource("tool", "approved", 1, "v1", "")
        {
            Capabilities = new ToolDescriptor(
                "approved",
                "v1",
                "test",
                "test",
                schema,
                schema,
                "none",
                "none",
                "none",
                10,
                true),
        };
        store.Catalog.AddResource(tool);
        JsonElement arguments = JsonSerializer.Deserialize<JsonElement>("{}");
        store.Catalog.CurrentBlock.Value = (run.RunId, "agent", "visit");
        try
        {
            for (int index = 0;
index < 2;
index++)
            {
                string question = "operation-" + index;
                store.Tools.StageToolApproval(
                    run.RunId,
                    "visit",
                    "agent",
                    tool,
                    arguments,
                    question);
                store.Blocks.WaitQuestions(store.GetRun("owner", run.RunId), ["visit"]);
                Assert.Equal(
                    question,
                    Assert.Single(
                    Decisions(store),
                    i => i.State == "pending").InteractionId);
                store.Commands.Send<RespondToInteractionCommand, Decision>(
                    new("owner", question, "approve", 1, "answer-" + index)).Require();
                Assert.Equal("visit", store.Blocks.ResolvedVisit(run.RunId, ["visit"]));
                using var operation = new OperationScope(
                    run.RunId,
                    "visit",
                    CancellationToken.None);
                string call = store.Tools.BeginLocalCall(run.RunId, "approved");
                using (new ToolInvocationScope(index == 1 ? "operation-0" : "unrelated"))
                    Assert.Throws<InvalidOperationException>(
                        () => store.Tools.ConsumeToolApproval(
                        run.RunId,
                        call,
                        tool,
                        arguments));
                using (new ToolInvocationScope(
                    question))
                    store.Tools.ConsumeToolApproval(
                                        run.RunId,
                                        call,
                                        tool,
                                        arguments);
                store.Tools.EndLocalCall(run.RunId, call, true);
                Assert.Null(store.Blocks.ResolvedVisit(run.RunId, ["visit"]));
            }
            Assert.Equal(2, Decisions(store).Count);
        }
        finally
        {
            store.Catalog.CurrentBlock.Value = null;
        }
    }

    /// <summary>Checks capability and budget enforcement for suspended work.</summary>
    [Fact]
    public void SuspendedWorkRequiresAnOperationCapabilityAndStillEnforcesBudget()
    {
        Run run = Admit();
        run = store.Commands.Next()!.Value.Run;
        store.Commands.Observe(run, "suspended");
        Assert.Throws<InvalidOperationException>(() => store.Records.Reserve(run.RunId, 2, 2));
        Assert.Throws<InvalidOperationException>(() => store.Tools.BeginLocalCall(run.RunId));
        using (new OperationScope(run.RunId, "visit", CancellationToken.None))
        {
            string attempt = store.Records.Reserve(run.RunId, 2, 2);
            Assert.Throws<InvalidOperationException>(() => store.Records.Reserve(run.RunId, 2, 2));
            Assert.True(store.Commands.Settle(run.RunId, attempt, 1, 1));
            string call = store.Tools.BeginLocalCall(run.RunId);
            store.Tools.EndLocalCall(run.RunId, call, true);
        }
        Assert.Throws<InvalidOperationException>(() => store.Tools.BeginLocalCall(run.RunId));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        using (new OperationScope(run.RunId, "visit", cancelled.Token))
            Assert.Throws<InvalidOperationException>(() => store.Tools.BeginLocalCall(run.RunId));
    }

    /// <summary>Checks that cancellation can reconcile after signaling work.</summary>
    [Fact]
    public void CancellationSignalsOperationsButDoesNotInterruptCancellationReconciliation()
    {
        var registry = new ActiveRunRegistry();
        using ActiveRunRegistry.Lease reconciliation = registry.Register(
            "run",
            CancellationToken.None,
            null,
            interruptible: false);
        using ActiveRunRegistry.Lease operation = registry.RegisterOperation(
            "run",
            "operation",
            CancellationToken.None);
        registry.Signal("run");
        Assert.True(operation.Token.IsCancellationRequested);
        Assert.False(reconciliation.Token.IsCancellationRequested);
    }

    /// <summary>Checks prompt fidelity and ownership enforcement.</summary>
    [Fact]
    public void ModelPromptsPreserveTextAndEnforceRunOwnership()
    {
        string run = Admit().RunId;
        store.Commands.Next();
        store.Catalog.Secrets.Register("private-key");
        store.Catalog.Secrets.Register("key-with-\"-quote");
        const string prompt = "\nRead <example> & respond.\n  Keep whitespace.";
        string attempt = store.Commands.Reserve(
            run,
            50,
            15,
            100,
            [new(
            "system",
            "Use private-key"), new(
            "user",
            prompt),
            new(
                "tool",
                "Tool result",
                JsonSerializer.SerializeToElement(
                new { result = "key-with-\"-quote" }))]);
        JsonElement parts = JsonSerializer.SerializeToElement(
            store.Records.ModelEvidence(
            "owner",
            run,
            attempt,
            "request").Value);
        Assert.Equal("Use [redacted]", parts[0].GetProperty("text").GetString());
        Assert.Equal(prompt, parts[1].GetProperty("text").GetString());
        Assert.Equal("[redacted]", parts[2].GetProperty("data").GetProperty("result").GetString());
        Assert.Throws<ApiError>(
            () => store.Records.ModelEvidence("other", run, attempt, "request"));
        Assert.Throws<ApiError>(() => store.Records.ModelInvocations("other", run));
        Assert.Throws<ApiError>(
            () => store.Records.ModelEvidence(
            "owner",
            Admit(
            "other").RunId,
            attempt,
            "request"));
        Assert.DoesNotContain(
            "example",
            JsonSerializer.Serialize(
            store.Records.ModelInvocations(
            "owner",
            run)));
    }

    /// <summary>Checks that publish failure rolls back revision history.</summary>
    [Fact]
    public void PublishRollsBackHistoryWhenDraftRevisionChanged()
    {
        JsonElement design = JsonSerializer.SerializeToElement(new { name = "test" });
        WorkflowDraft stale = store.Commands.Send<SaveDraftCommand, WorkflowDraft>(
                new("demo", 0, null, design)).Require();
        WorkflowDraft latest = store.Commands.Send<SaveDraftCommand, WorkflowDraft>(
                new("demo", stale.Revision, null, design)).Require();
        var file = new DefinitionFile("demo", "v1", "{}", "demo.json");
        Assert.Throws<ApiError>(() => store.Commands.Send<PublishDraftCommand, WorkflowDraft>(
                new(file, stale)).Require());
        Assert.Empty(store.Queries.Get<FilesQuery, List<WorkflowFileReference>>(new()).Require());
        Assert.Empty(store.Queries.Get<HistoryVersionsQuery, List<string>>(new("demo")).Require());
        Assert.Equal(
            latest.Revision,
            store.Queries.Get<DraftQuery, WorkflowDraft?>(new("demo")).Require()!.Revision);
        Assert.Equal(
            file.Version,
            store.Commands.Send<PublishDraftCommand, WorkflowDraft>(
                new(file, latest)).Require().Basis);
        Assert.Equal(
            new WorkflowFileReference(
            file.Id,
            file.Version,
            file.Path),
            Assert.Single(
            store.Queries.Get<FilesQuery, List<WorkflowFileReference>>(new()).Require()));
        Assert.Equal(
            file.Body,
            store.Queries.Get<RevisionBodyQuery, string?>(new(file.Version)).Require());
    }

    /// <summary>Checks callable lookup for inactive and preview revisions.</summary>
    [Fact]
    public void CallableRevisionIndexIncludesInactiveAndPreviewContracts()
    {
        const string body = """{"design":{"callable":{}}}""";
        store.Commands.Send<RecordDefinitionCommand, int>(
                new(new("demo", "v1", body, "demo.json"), true)).Require();
        store.Commands.Send<RecordDefinitionCommand, int>(
                new(new("demo", "v2", "{}", "demo.json"), true)).Require();
        store.Commands.Send<RecordDefinitionCommand, int>(
                new(new("demo", "preview", body, "demo.json"), false)).Require();
        Assert.Equal(
            new[] { "preview", "v1" },
            store.Queries.Get<CallableRevisionsQuery, List<string>>(new()).Require().Order());
        Assert.True(store.Queries.Get<IsPublishedQuery, bool>(new("demo", "v1")).Require());
        Assert.False(store.Queries.Get<IsPublishedQuery, bool>(new("demo", "preview")).Require());
    }

    /// <summary>Checks that concurrent attempts cannot double-reserve capacity.</summary>
    [Fact]
    public async Task ConcurrentAttemptsNeverReserveTheSameRemainingCapacity()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(
            Path.Combine(dir.FullName, "concurrent.db"),
            new ExecutionLimits(CumulativeInput: 65536, ReuseSettledReservations: false));
        string id = store
            .Admit("owner", new("echo", "orux-echo-v1", "hello", "test", null, "test"))
            .RunId;
        store.Commands.Next();
        int[] calls = await Task.WhenAll(
            Enumerable.Range(0, 32).Select(
            _ => Task.Run(
            () =>
        {
            try
            {
                string key = store.Records.Reserve(id, 16384, 256);
                Assert.True(store.Records.Settle(id, key, 16, 4, 3, 2));
                return 1;
            }
            catch (InvalidOperationException)
            {
                return 0;
            }
        })));
        Assert.InRange(calls.Sum(), 1, 4);
        Usage usage = store.Records.GetUsage("owner", id);
        Assert.Equal(calls.Sum(), usage.Calls);
        Assert.Equal(usage.Calls * 256, usage.ReservedOutput);
        Assert.Equal(usage.Calls * 3, usage.ReportedCachedInput);
        Assert.Equal(usage.Calls * 2, usage.ReportedReasoning);
    }

    /// <summary>Checks that settlement retries retain one receipt.</summary>
    [Fact]
    public void SettlementRetriesKeepOneReceipt()
    {
        Run run = Admit();
        store.Commands.Next();
        string attempt = store.Records.Reserve(run.RunId, 20, 10);
        Assert.True(store.Records.Settle(run.RunId, attempt, 12, 3));
        Assert.True(store.Records.Settle(run.RunId, attempt, 12, 3));
        Assert.Throws<InvalidOperationException>(
            () => store.Records.Settle(run.RunId, attempt, 11, 3));
        Assert.Equal(
            "settled",
            Assert.Single(
            store.Records.ModelInvocations(
            "owner",
            run.RunId).Items).Status);
        Assert.Equal(12, store.Records.GetUsage("owner", run.RunId).ReportedInput);
    }

    /// <summary>Checks that reported usage takes precedence over estimates.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EstimateOverrunIsChargedEvenWithoutRefunds(bool reuse)
    {
        using ApplicationRuntime db = SqliteDatabase.Open(
            Path.Combine(dir.FullName, "estimate.db"),
            new ExecutionLimits(CumulativeInput: 500, ReuseSettledReservations: reuse));
        string id = db.Admit(
            "owner",
            new("echo", "orux-echo-v1", "hello", "test", null, "test")).RunId;
        db.Commands.Next();
        string attempt = db.Records.Reserve(id, 80, 10);
        Assert.True(db.Records.Settle(id, attempt, 400, 1, estimatedInput: true));
        Assert.True(db.Records.Settle(id, attempt, 400, 1, estimatedInput: true));
        Assert.Equal(
            "input_budget_limit",
            Assert.Throws<InvalidOperationException>(
                () => db.Records.Reserve(id, 101, 10)).Message);
        string last = db.Records.Reserve(id, 100, 10);
        Assert.True(db.Records.Settle(id, last, 110, 1, estimatedInput: true));
        Assert.Equal(510, db.Records.GetUsage("owner", id).ReportedInput);
        Assert.Equal(0, db.Records.GetUsage("owner", id).Unsettled);
        Assert.Equal(
            "input_budget_limit",
            Assert.Throws<InvalidOperationException>(() => db.Records.Reserve(id, 1, 1)).Message);
    }

    /// <summary>Checks that only confirmed usage releases reserved capacity.</summary>
    [Fact]
    public void DefaultsReuseOnlyConfirmedCapacityAcrossRepeatedTurns()
    {
        string run = Admit().RunId;
        store.Commands.Next();
        for (int i = 0;
i < 12;
i++)
        {
            string attempt = store.Records.Reserve(run, 50000, 2048);
            Assert.True(store.Records.Settle(run, attempt, 1000, 12));
        }
        Assert.Equal(12000, store.Records.GetUsage("owner", run).ReportedInput);
        Assert.Equal(
            "provider_call_limit",
            Assert.Throws<InvalidOperationException>(
                () => store.Records.Reserve(run, 1, 1)).Message);
    }

    /// <summary>Checks that a budget overshoot blocks further attempts.</summary>
    [Fact]
    public void OvershootBlocksSubsequentProviderAttempts()
    {
        string id = Admit().RunId;
        store.Commands.Next();
        string attempt = store.Records.Reserve(id, 50, 15);
        Assert.False(store.Records.Settle(id, attempt, 51, 14));
        Assert.Throws<InvalidOperationException>(() => store.Records.Reserve(id, 50, 15));
        Assert.Equal(1, store.Records.GetUsage("owner", id).Unsettled);
    }

    /// <summary>Checks idempotency when the default workflow changes.</summary>
    [Fact]
    public void IdenticalPayloadStillResolvesAfterDefaultChanges()
    {
        store.Sessions.SetDefault("owner", "echo");
        using JsonDocument doc = JsonDocument.Parse(
            """{"input":{"prompt":"test"},"idempotencyKey":"abc"}""");
        Submission Parse() =>
            Submission.Parse(doc.RootElement, null, null, store.Queries, store.Catalog, "owner");
        Run run = store.Admit("owner", Parse());
        store.Sessions.SetDefault("owner", "confirm");
        Assert.Equal(run.RunId, store.Admit("owner", Parse()).RunId);
        Assert.Throws<ApiError>(() => store.GetRun("another", run.RunId));
    }

    /// <summary>Checks occurrence pagination without replaying events.</summary>
    [Fact]
    public void RecordPaginationPreservesOccurrencesWithoutEventReplay()
    {
        string id = Admit().RunId;
        for (int i = 0;
i < 140;
i++)
            store.Records.RecordActivity(
                        id,
                        "activity",
                        i.ToString(),
                        "activity.completed");
        RecordPage<ActivityOccurrence> first = store.Records.Occurrences("owner", id, limit: 100);
        Assert.Equal(100, first.Items.Count);
        Assert.Equal(40, store.Records.Occurrences("owner", id, first.NextCursor, 100).Items.Count);
        Assert.True(store.Records.RecordChange("owner", id).Revision >= 140);
    }

    /// <summary>Checks that a decision and cancellation cannot both win.</summary>
    [Fact]
    public void DecisionAndCancelHaveOneWinner()
    {
        string id = Admit().RunId;
        Run run = store.Commands.Next()!.Value.Run;
        store.Blocks.StageQuestion(
            id,
            "question",
            "confirm",
            "Confirmation",
            "Confirm",
            "Approve?",
            ["approve", "reject"]);
        store.Blocks.WaitQuestions(run, ["question"]);
        Decision i = Decisions(store).Single();
        store.CancelRun("owner", id);
        Assert.Throws<ApiError>(
            () => store.Commands.Send<RespondToInteractionCommand, Decision>(
                      new("owner", i.InteractionId, "approve", 1, "decision")).Require());
        Assert.Equal("cancelled", Decisions(store).Single().State);
    }

    /// <summary>Checks admission rollback on a record update failure.</summary>
    [Fact]
    public void FailingRecordUpdateRollsBackAdmission()
    {
        using var connection = new SqliteConnection(
            "Data Source=" + Path.Combine(
            dir.FullName,
            "store.db"));
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "CREATE TRIGGER record_fault BEFORE UPDATE OF record_revision " +
            "ON runs BEGIN SELECT RAISE(ABORT,'fault'); END;";
        command.ExecuteNonQuery();
        Assert.Throws<SqliteException>(() => Admit());
        Assert.Empty(store.ListRuns("owner"));
        command.CommandText = "DROP TRIGGER record_fault";
        command.ExecuteNonQuery();
        Assert.Equal("queued", Admit().State);
    }

    /// <summary>Checks replay and conflicting requests after reopening the ledger.</summary>
    [Fact]
    public void AdmissionFingerprintSurvivesRestart()
    {
        string path = Path.Combine(dir.FullName, "replay.db");
        var request = new Submission("echo", "orux-echo-v1", "hello", "key", null, "fp");
        string id;
        using (ApplicationRuntime original = SqliteDatabase.Open(path))
            id = original.Admit("owner", request).RunId;
        using ApplicationRuntime reopened = SqliteDatabase.Open(path);
        Assert.Equal(id, reopened.Admit("owner", request).RunId);
        Submission changed = request with { Fingerprint = "changed" };
        ApiError error = Assert.Throws<ApiError>(() => reopened.Admit("owner", changed));
        Assert.Equal("idempotency_conflict", error.Message);
        Assert.Equal(id, reopened.Admit("owner", request).RunId);
    }

    /// <summary>Checks earlier admissions survive a full database.</summary>
    [Fact]
    public void FullDatabasePreservesEarlierAdmissionsAndRejectsPartialWrites()
    {
        using ApplicationRuntime bounded =
            SqliteDatabase.Open(Path.Combine(dir.FullName, "bounded.db"), databaseMiB: 1);
        string payload = new string('x', 8192);
        Run? first = null;
        int admitted = 0;
        for (;
admitted < 256;
admitted++)
        {
            string key = $"request-{admitted}";
            var input = new Submission("echo", "orux-echo-v1", payload, key, null, key);
            try
            {
                Run run = bounded.Admit("owner", input);
                first ??= run;
            }
            catch (SqliteException error) when (error.SqliteErrorCode == 13)
            {
                Assert.Null(bounded.PriorRun("owner", key, key));
                break;
            }
        }
        Assert.InRange(admitted, 1, 255);
        Assert.Equal(
            first!.RunId,
            bounded.PriorRun("owner", "request-0", "request-0")!.RunId);
        Assert.Equal("queued", bounded.Records.Execution("owner", first.RunId).Status);
    }

    /// <summary>Checks that startup cannot silently abandon work under another identity.</summary>
    [Fact]
    public void InstanceRejectsForeignLedgerBeforeDispatch()
    {
        string path = Path.Combine(dir.FullName, "previous.db");
        using (ApplicationRuntime prior = SqliteDatabase.Open(path))
            prior.Admit("previous", new("echo", "orux-echo-v1", "hello", "key", null, "key"));

        var catalog = new Catalog();
        catalog.Access.Configure("local", null);
        Assert.Throws<InvalidDataException>(() => SqliteDatabase.Open(path, catalog: catalog));
        using ApplicationRuntime original = SqliteDatabase.Open(path);
        Assert.Equal("queued", original.ListRuns("previous").Single().State);
    }

    /// <summary>Checks recovery of queued work before dispatch.</summary>
    [Fact]
    public void QueuedAdmissionReopensBeforeAnyAcknowledgmentOrDispatch()
    {
        string path = Path.Combine(dir.FullName, "crash.db");
        var submitted = new Submission(
            "echo",
            "orux-echo-v1",
            "safe",
            "retry",
            null,
            "fingerprint");
        Run initial;
        using (ApplicationRuntime first = SqliteDatabase.Open(path))
            initial = first.Admit("owner", submitted);
        using ApplicationRuntime recovered = SqliteDatabase.Open(path);
        Assert.Equal(initial.RunId, recovered.Admit("owner", submitted).RunId);
        Assert.Equal(initial.RunId, recovered.Commands.Next()!.Value.Run.RunId);
        Assert.Null(recovered.Commands.Next());
    }

    /// <summary>New providers do not change the available connections of an existing run.</summary>
    [Fact]
    public void ProviderSnapshotSurvivesAdditionalConnectionOnRestart()
    {
        string path = Path.Combine(dir.FullName, "providers.db");
        var firstCatalog = new Catalog();
        firstCatalog.AddResource(new("provider", "first", 1, "v1", ""));
        firstCatalog.SealPolicy(null, new());
        Run run;
        using (ApplicationRuntime first = SqliteDatabase.Open(path, catalog: firstCatalog))
            run =
                first.Admit("owner", new("echo", "orux-echo-v2", "hello", "key", null, "key"));

        var nextCatalog = new Catalog();
        nextCatalog.AddResource(new("provider", "first", 1, "v1", ""));
        nextCatalog.AddResource(new("provider", "second", 1, "v1", ""));
        nextCatalog.SealPolicy(null, new());
        using ApplicationRuntime recovered = SqliteDatabase.Open(path, catalog: nextCatalog);
        Assert.True(recovered.Queries.PolicyCurrent(run));
        recovered.Tools.DemandResource(run.RunId, "provider", "first");
        Assert.Throws<InvalidOperationException>(
            () => recovered.Tools.DemandResource(run.RunId, "provider", "second"));
        Run next = recovered.Admit(
            "owner",
            new("echo", "orux-echo-v2", "hello", "next", null, "next"));
        recovered.Tools.DemandResource(next.RunId, "provider", "second");
    }

    /// <summary>Recovery still rejects changes to a provider in the run snapshot.</summary>
    [Fact]
    public void ProviderSnapshotRejectsChangedConnectionOnRestart()
    {
        string path = Path.Combine(dir.FullName, "changed-provider.db");
        var firstCatalog = new Catalog();
        firstCatalog.AddResource(new("provider", "first", 1, "v1", ""));
        firstCatalog.SealPolicy(null, new());
        Run run;
        using (ApplicationRuntime first = SqliteDatabase.Open(path, catalog: firstCatalog))
            run =
                first.Admit("owner", new("echo", "orux-echo-v2", "hello", "key", null, "key"));

        var changedCatalog = new Catalog();
        changedCatalog.AddResource(new("provider", "first", 1, "v2", ""));
        changedCatalog.SealPolicy(null, new());
        using ApplicationRuntime recovered = SqliteDatabase.Open(path, catalog: changedCatalog);
        Assert.False(recovered.Queries.PolicyCurrent(run));
        Assert.Throws<InvalidOperationException>(
            () => recovered.Tools.DemandResource(run.RunId, "provider", "first"));
    }

    /// <summary>Changes to grants do not expand a run's admitted providers.</summary>
    [Fact]
    public void ProviderSnapshotRespectsChangingGrants()
    {
        var catalog = new Catalog();
        catalog.AddResource(new("provider", "first", 1, "v1", ""));
        catalog.AddResource(new("provider", "second", 1, "v1", ""));
        catalog.Access.Configure("owner", new HashSet<string> { "provider/first" });
        using ApplicationRuntime ledger =
            SqliteDatabase.Open(Path.Combine(dir.FullName, "grants.db"), catalog: catalog);
        Run run =
            ledger.Admit("owner", new("echo", "orux-echo-v2", "hello", "key", null, "key"));

        catalog.Access.Configure("owner", new HashSet<string> { "provider/second" });
        Assert.Throws<InvalidOperationException>(
            () => ledger.Tools.DemandResource(run.RunId, "provider", "first"));
        Assert.Throws<InvalidOperationException>(
            () => ledger.Tools.DemandResource(run.RunId, "provider", "second"));
    }

    /// <summary>Non-provider policy changes still invalidate recovery.</summary>
    [Fact]
    public void ProviderSnapshotRetainsNonProviderPolicyChecks()
    {
        string path = Path.Combine(dir.FullName, "other-policy.db");
        var originalCatalog = new Catalog();
        originalCatalog.AddResource(new("tool", "first", 1, "v1", ""));
        originalCatalog.SealPolicy(null, new());
        Run run;
        using (ApplicationRuntime original = SqliteDatabase.Open(path, catalog: originalCatalog))
            run =
                original.Admit(
                    "owner",
                    new("echo", "orux-echo-v2", "hello", "key", null, "key"));

        var changedCatalog = new Catalog();
        changedCatalog.AddResource(new("tool", "first", 1, "v2", ""));
        changedCatalog.SealPolicy(null, new());
        using ApplicationRuntime changed = SqliteDatabase.Open(path, catalog: changedCatalog);
        Assert.False(changed.Queries.PolicyCurrent(run));
    }

    /// <summary>Restart never invents missing provider permissions.</summary>
    [Fact]
    public void MissingSnapshotBlocksRecovery()
    {
        string path = Path.Combine(dir.FullName, "missing-snapshot.db");
        var originalCatalog = new Catalog();
        originalCatalog.AddResource(new("provider", "first", 1, "v1", ""));
        originalCatalog.SealPolicy(null, new());
        Run run;
        using (ApplicationRuntime original = SqliteDatabase.Open(path, catalog: originalCatalog))
            run =
                original.Admit(
                    "owner",
                    new("echo", "orux-echo-v2", "hello", "key", null, "key"));
        using (var db = new SqliteConnection("Data Source=" + path))
        {
            db.Open();
            using SqliteCommand command = db.CreateCommand();
            command.CommandText = "DELETE FROM snapshot_providers; DELETE FROM provider_snapshots";
            command.ExecuteNonQuery();
        }
        var changedCatalog = new Catalog();
        changedCatalog.AddResource(new("provider", "first", 1, "v1", ""));
        changedCatalog.AddResource(new("provider", "second", 1, "v1", ""));
        changedCatalog.SealPolicy(null, new());
        using (ApplicationRuntime changed = SqliteDatabase.Open(path, catalog: changedCatalog))
        {
            Assert.False(changed.Queries.PolicyCurrent(run));
            Assert.Throws<InvalidOperationException>(
                () => changed.Tools.DemandResource(run.RunId, "provider", "second"));
        }
        using (ApplicationRuntime unchanged = SqliteDatabase.Open(path, catalog: originalCatalog))
            Assert.False(unchanged.Queries.PolicyCurrent(run));
    }

    /// <summary>Checks that an obsolete database requires a reset.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    public void ObsoleteDevelopmentDatabaseRequiresExplicitReset(int version)
    {
        string path = Path.Combine(dir.FullName, "old.db");
        using (var old = new SqliteConnection("Data Source=" + path))
        {
            old.Open();
            using SqliteCommand command = old.CreateCommand();
            command.CommandText = $"CREATE TABLE prior(id INTEGER); PRAGMA user_version={version}";
            command.ExecuteNonQuery();
        }
        InvalidDataException error =
            Assert.Throws<InvalidDataException>(() => SqliteDatabase.Open(path));
        Assert.Contains("Reset Orux state", error.Message);
    }

    /// <summary>Checks that local calls debit the same tool budget.</summary>
    [Fact]
    public void DuplicateLocalCallsShareOneToolBudget()
    {
        using ApplicationRuntime db = SqliteDatabase.Open(
            Path.Combine(
            dir.FullName,
            "limit.db"),
            new ExecutionLimits(
            Tools: 1));
        Run run =
            db.Admit("owner", new Submission("echo", "orux-echo-v1", "x", "key", null, "fp"));
        db.Commands.Next();
        string call = db.Tools.BeginLocalCall(run.RunId);
        db.Tools.EndLocalCall(run.RunId, call, true);
        Assert.Throws<InvalidOperationException>(() => db.Tools.BeginLocalCall(run.RunId));
        Assert.Throws<InvalidOperationException>(() => db.Tools.ServiceName(run.RunId));
    }

    /// <summary>Checks decision expiry without waiting for the sweep.</summary>
    [Fact]
    public void DecisionExpiryIsCheckedBeforeTheWorkerSweep()
    {
        string id = Admit().RunId;
        store.Blocks.StageQuestion(
            id,
            "question",
            "confirm",
            "Confirmation",
            "Confirm",
            "Approve?",
            ["approve", "reject"]);
        store.Blocks.WaitQuestions(store.Commands.Next()!.Value.Run, ["question"]);
        using var connection = new SqliteConnection(
            "Data Source=" + Path.Combine(
            dir.FullName,
            "store.db"));
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            "UPDATE block_questions SET expires='2000-01-01T00:00:00.0000000+00:00'";
        command.ExecuteNonQuery();
        Decision i = Decisions(store).Single();
        Assert.Throws<ApiError>(
            () => store.Commands.Send<RespondToInteractionCommand, Decision>(
                      new("owner", i.InteractionId, "approve", 1, "late")).Require());
        store.Commands.Release(id);
        Assert.Equal("cancelling", store.Commands.Next()!.Value.Run.State);
        Assert.Equal("expired", Decisions(store).Single().State);
    }

    /// <summary>Checks resource and redaction isolation between hosts.</summary>
    [Fact]
    public void HostsKeepResourcesAndRedactionIsolated()
    {
        using ApplicationRuntime other =
            SqliteDatabase.Open(Path.Combine(dir.FullName, "other.db"));
        store.Catalog.AddResource(new("test", "private", 1, "v1", ""));
        store.Catalog.Secrets.Register("first-host-secret");
        Assert.Empty(other.Catalog.Resources);
        using JsonDocument doc = JsonDocument.Parse(
            """{"workflow":"echo","input":{"prompt":"first-host-secret"},"idempotencyKey":"k"}""");
        Assert.Throws<ApiError>(
            () =>
                Submission.Parse(
                    doc.RootElement,
                    null,
                    null,
                    store.Queries,
                    store.Catalog,
                    "same"));
        Assert.Equal(
            "first-host-secret",
            Submission.Parse(
            doc.RootElement,
            null,
            null,
            other.Queries,
            other.Catalog,
            "same").Prompt);
    }

    /// <summary>Checks rollback of checkpoint data on a terminal write fault.</summary>
    [Fact]
    public void TerminalRecordFaultRollsBackCheckpointAndRevision()
    {
        RunSession session = store.Sessions.CreateSession("owner", "echo");
        Run admitted = store.Admit(
            "owner",
            new(
            "echo",
            session.WorkflowVersion!,
            "hello",
            "key",
            session.SessionId,
            "fp"));
        Run run = store.Commands.Next()!.Value.Run;
        store.Sessions.StageCheckpoint(run.RunId, "agent", "binding", "saved");
        using var connection = new SqliteConnection(
            "Data Source=" + Path.Combine(
            dir.FullName,
            "store.db"));
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "CREATE TRIGGER terminal_fault BEFORE UPDATE OF record_revision " +
            "ON runs WHEN NEW.state='completed' BEGIN SELECT RAISE(ABORT,'fault'); END;";
        command.ExecuteNonQuery();
        Assert.Throws<SqliteException>(
            () => store.Commands.Observe(run, "completed", JsonSerializer.SerializeToElement(
                "hello")));
        Assert.Equal(0, store.Sessions.Session("owner", session.SessionId).Revision);
        Assert.Equal(
            "saved",
            store.Sessions.Checkpoint(
            admitted.RunId,
            "agent",
            "binding")); // Still staged, not committed.
        command.CommandText =
            "SELECT max(current) FROM context_values WHERE context='session/"
            + session.SessionId
            + "'";
        Assert.Equal(DBNull.Value, command.ExecuteScalar());
        command.CommandText = "DROP TRIGGER terminal_fault";
        command.ExecuteNonQuery();
        store.Commands.Observe(run, "completed", JsonSerializer.SerializeToElement("hello"));

        Assert.Equal(1, store.Sessions.Session("owner", session.SessionId).Revision);
        Assert.Equal("saved", store.Sessions.Checkpoint(run.RunId, "agent", "binding"));
        store.Commands.Observe(run, "completed", JsonSerializer.SerializeToElement("hello"));
        store.Commands.Release(run.RunId);
        store.Commands.Release(run.RunId);
        Assert.Equal(1, store.Sessions.Session("owner", session.SessionId).Revision);
        // Released snapshots are reclaimed. Verify publication through a fresh checkout.
        store.Admit(
            "owner",
            new("echo", session.WorkflowVersion!, "hello", "next", session.SessionId, "next"));
        Run next = store.Commands.Next()!.Value.Run;
        Assert.Equal("saved", store.Sessions.Checkpoint(next.RunId, "agent", "binding"));
    }

    /// <summary>Checks that a stale suspension cannot discard a completion wakeup.</summary>
    [Fact]
    public void NativeCompletionWakeupSurvivesAnOlderDispatcherSuspension()
    {
        Admit();
        Run run = store.Commands.Next()!.Value.Run;
        store.Commands.ResumeOperation(run.RunId);
        store.Blocks.WaitQuestions(run, []);
        Assert.Equal("resuming", store.GetRun("owner", run.RunId).State);
        store.Commands.Release(run.RunId);
        Run resumed = store.Commands.Next()!.Value.Run;
        store.Commands.Observe(resumed, "completed", JsonSerializer.SerializeToElement("done"));
        store.Commands.ResumeOperation(run.RunId);
        Assert.Equal("completed", store.GetRun("owner", run.RunId).State);
    }

    /// <summary>Checks that agent checkpoints remain distinct and commit together.</summary>
    [Fact]
    public void AgentCheckpointsAreIndependentAndCommitTogether()
    {
        RunSession session = store.Sessions.CreateSession("owner", "echo");
        store.Admit(
            "owner",
            new(
            "echo",
            session.WorkflowVersion!,
            "hello",
            "first",
            session.SessionId,
            "fp"));
        Run run = store.Commands.Next()!.Value.Run;
        Parallel.Invoke(
            () => store.Sessions.StageCheckpoint(run.RunId, "agent-a", "provider-a", "first"),
            () => store.Sessions.StageCheckpoint(run.RunId, "agent-b", "provider-b", "second"));
        Assert.Equal("first", store.Sessions.Checkpoint(run.RunId, "agent-a", "provider-a"));
        Assert.Equal("second", store.Sessions.Checkpoint(run.RunId, "agent-b", "provider-b"));
        Assert.Throws<InvalidDataException>(
            () => store.Sessions.Checkpoint(
            run.RunId,
            "agent-a",
            "changed"));
        store.Commands.Observe(run, "completed", JsonSerializer.SerializeToElement("hello"));
        store.Commands.Release(run.RunId);
        Run next = store.Admit(
            "owner",
            new(
            "echo",
            session.WorkflowVersion!,
            "again",
            "second",
            session.SessionId,
            "fp"));
        Assert.Equal(next.RunId, store.Commands.Next()!.Value.Run.RunId);
        Assert.Equal("first", store.Sessions.Checkpoint(next.RunId, "agent-a", "provider-a"));
        Assert.Equal("second", store.Sessions.Checkpoint(next.RunId, "agent-b", "provider-b"));
        Assert.Null(store.Sessions.Checkpoint(next.RunId, "another-agent", "provider-a"));
    }

    /// <summary>Checks that skill loading rejects symlinks.</summary>
    [Fact]
    public void SkillLoaderRejectsSymlinkedContent()
    {
        DirectoryInfo skill = Directory.CreateDirectory(
            Path.Combine(
            dir.FullName,
            "skills",
            "test"));
        string outside = Path.Combine(dir.FullName, "outside");
        File.WriteAllText(outside, "---\nname: test\ndescription: x\n---\nbody");
        File.CreateSymbolicLink(Path.Combine(skill.FullName, "SKILL.md"), outside);
        Assert.Throws<InvalidDataException>(() => new Skills(skill.Parent!.FullName));
    }
}
