using System.Text.Json;
using Microsoft.Data.Sqlite;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Tests SQLite workflow state, accounting, and recovery.</summary>
public sealed class StoreTests : IDisposable
{
    private readonly DirectoryInfo dir = Directory.CreateTempSubdirectory();
    private readonly RunStore store;
    /// <summary>Creates an isolated SQLite store for the test.</summary>
    public StoreTests() => store = new RunStore(Path.Combine(dir.FullName, "store.db"));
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

    /// <summary>Preserves session pins and omitted label fields.</summary>
    [Fact]
    public void SessionLabelPreservesPinsAndOmittedFields()
    {
        ISessionCommands commands = store;
        ISessionQueries queries = store;
        RunSession session = commands.CreateSession("owner", "echo", "orux-echo-v1");
        string id = session.SessionId;
        store.LabelSession("owner", id, "  Example  ", true);
        Assert.Empty(queries.Sessions("owner"));
        Assert.Throws<ApiError>(() => store.LabelSession("owner", id, "bad\nlabel", false));
        RunSession archived = Assert.Single(store.Sessions("owner", true));
        Assert.Equal("Example", archived.Title);
        Assert.True(archived.Draft);
        Assert.Equal(session.WorkflowVersion, archived.WorkflowVersion);
        store.LabelSession("owner", id, null, false);
        Assert.Equal("Example", queries.Session("owner", id).Title);
        Assert.Throws<ApiError>(() => queries.Session("other", id));
    }

    /// <summary>Checks that a refused upgrade leaves the ledger at the original version.</summary>
    [Fact]
    public void IncompleteLedgerRollsBackUpgrade()
    {
        string path = Path.Combine(dir.FullName, "partial.db");
        using var db = new SqliteConnection($"Data Source={path};Pooling=False");
        db.Open();
        using SqliteCommand command = db.CreateCommand();
        command.CommandText = """
            CREATE TABLE sessions(id TEXT PRIMARY KEY);
            CREATE TABLE attempts(id TEXT PRIMARY KEY);
            CREATE TABLE section_reports(attempt TEXT);
            CREATE TABLE prompt_changes(attempt TEXT);
            CREATE TABLE cache_writes(attempt TEXT);
            CREATE TABLE usage_detail(attempt TEXT);
            CREATE TABLE brain_origins(run TEXT PRIMARY KEY,event TEXT);
            CREATE TABLE brain_decisions(run TEXT PRIMARY KEY,decision TEXT);
            CREATE TABLE discovery_runs(run TEXT PRIMARY KEY,item TEXT);
            INSERT INTO brain_origins VALUES('run','event');
            INSERT INTO brain_decisions VALUES('run','pending');
            PRAGMA user_version=12;
            """;
        command.ExecuteNonQuery();
        // The missing local_calls table causes a failure after the first two drops.
        Assert.Throws<SqliteException>(() => new RunStore(path));
        command.CommandText = "SELECT decision FROM brain_decisions WHERE run='run'";
        Assert.Equal("pending", command.ExecuteScalar());
        command.CommandText = "PRAGMA user_version";
        Assert.Equal(12L, command.ExecuteScalar());
        command.CommandText = "SELECT count(*) FROM pragma_table_info('brain_origins')";
        Assert.Equal(2L, command.ExecuteScalar());
    }

    /// <summary>Requires a table mapping for each application table in a fresh ledger.</summary>
    [Fact]
    public void StoresCoverTheLedgerSchema()
    {
        string path = Path.Combine(dir.FullName, "catalog.db");
        // Live environment refresh adds the execution catalog during startup.
        var catalog = new Catalog();
        catalog.Access.RefreshEnvironments = _ => { };
        using var ledger = new RunStore(path, catalog: catalog);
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
            expected.Add(reader.GetString(0).Replace("_", "") + "Map");
        // These tables exist only on the writer's connection.
        expected.Add(nameof(DispatchingMap));
        expected.Add(nameof(RetiredContextsMap));

        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.NonPublic;
        string[] mappings = typeof(SqliteWriteContext).GetProperties(flags)
            .Select(property => property.PropertyType)
            .Where(type => type.Name.EndsWith("Store", StringComparison.Ordinal))
            .SelectMany(type => type.GetProperties(flags))
            .Select(property => property.PropertyType.Name)
            .Where(name => name.EndsWith("Map", StringComparison.Ordinal))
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
        Assert.Empty(store.SearchMemories("owner", "", null, 0).Items);
        const string text = "O'Brien keeps @owner and $1 as text";
        Assert.Equal(1, store.SaveMemory("owner", id, text, 0).Revision);
        Assert.Throws<ApiError>(() => store.SaveMemory("owner", id, "stale", 0));
        OperatorMemory row = Assert.Single(store.SearchMemories("owner", "keeps", id, 0).Items);
        Assert.Equal(text, row.Text);
        Assert.Equal(id, row.RunId);
        Assert.Null(row.SessionId);
        Assert.Empty(store.SearchMemories("other", "", null, 0).Items);
        Assert.Equal(2, store.ForgetMemory("owner", id, 1).Revision);
        Assert.Empty(store.SearchMemories("owner", "keeps", null, 0).Items);
        Assert.Throws<ApiError>(() => store.SaveMemory("owner", id, "stale", 1));
    }

    /// <summary>Queries see only committed workflow revisions.</summary>
    [Fact]
    public void WorkflowRolesShareThePublicationTransaction()
    {
        IWorkflowQueries queries = store.Definitions;
        IWorkflowCommands commands = store.Definitions;
        const string id = "draft";
        JsonElement design = JsonSerializer.SerializeToElement(new { name = id });
        WorkflowDraft initial = commands.SaveDraft(id, 0, null, design);
        WorkflowDraft current = commands.SaveDraft(id, initial.Revision, null, design);
        var file = new DefinitionFile(id, "v1", "{}", "draft.json");
        Assert.Throws<ApiError>(() => commands.PublishDraft(file, initial));
        Assert.Null(queries.RevisionBody(file.Version));
        Assert.Empty(queries.Files());
        Assert.Equal(current.Revision, queries.Draft(id)!.Revision);
        commands.PublishDraft(file, current);
        Assert.Equal(file.Body, queries.RevisionBody(file.Version));
        Assert.Equal(file.Path, Assert.Single(queries.Files()).Path);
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
        store.RecordActivity(run, row.Id, "visit", "activity.started", title: row.Title);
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
        Assert.Throws<SqliteException>(() => store.RouteVisit(run, "visit", row, output, routes));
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
        store.RouteVisit(run, "visit", row, output, routes);
        command.CommandText = "SELECT outcomes FROM activity_occurrences WHERE visit='visit'";
        Assert.Equal("""["left","right"]""", command.ExecuteScalar());
    }

    /// <summary>A stale dispatcher cannot replace a newer suspended state.</summary>
    [Fact]
    public void CheckpointsRequireTheCurrentRevision()
    {
        string run = Admit().RunId;
        ICheckpoints checkpoints = store;
        Assert.Null(checkpoints.Read(run));
        checkpoints.Save(run, 0, "1");
        Assert.Throws<InvalidDataException>(() => checkpoints.Save(run, 0, "2", observed: true));
        Assert.Null(store.Execution("owner", run).NativeCheckpointObservedAt);
        checkpoints.Save(run, 1, "3", observed: true);
        Assert.NotNull(store.Execution("owner", run).NativeCheckpointObservedAt);
        Assert.Throws<InvalidDataException>(() => checkpoints.Save(run, 1, "4"));
        Assert.Equal("3", checkpoints.Read(run));
    }

    /// <summary>Only a new completion may wake a waiting dispatcher.</summary>
    [Fact]
    public void OperationReceiptsPreserveTheFirstResult()
    {
        Admit();
        Run run = store.Next()!.Value.Run;
        ICheckpoints checkpoints = store;
        checkpoints.Complete(run.RunId, "first", "1");
        Assert.Equal("running", store.Get("owner", run.RunId).State);
        store.WaitQuestions(run, []);
        checkpoints.Complete(run.RunId, "first", "2");
        Assert.Equal("1", checkpoints.Receipt(run.RunId, "first"));
        Assert.Equal("suspended", store.Get("owner", run.RunId).State);
        checkpoints.Complete(run.RunId, "second", "3");
        Assert.Equal("resuming", store.Get("owner", run.RunId).State);
    }

    /// <summary>One faulty observer cannot undo or interrupt cancellation.</summary>
    [Fact]
    public void CancellationSurvivesObserverFailure()
    {
        var active = new ActiveRunRegistry();
        using var ledger = new RunStore(Path.Combine(dir.FullName, "cancel.db"), active: active);
        Run run = ledger.Admit("owner", new("echo", "orux-echo-v1", "hello", "k", null, "k"));
        ledger.Next();
        using ActiveRunRegistry.Lease first = active.RegisterOperation(run.RunId, "first", default);
        using ActiveRunRegistry.Lease other = active.RegisterOperation(run.RunId, "next", default);
        using CancellationTokenRegistration callback = first.Token.Register(
            () => throw new InvalidOperationException());
        Assert.Equal("cancelling", ledger.Cancel("owner", run.RunId).State);
        Assert.True(other.Token.IsCancellationRequested);
        Assert.Equal("cancelling", ledger.Get("owner", run.RunId).State);
    }

    /// <summary>Checks approval isolation across operations of one occurrence.</summary>
    [Fact]
    public void RepeatedToolApprovalsBelongToDistinctOperationsOfOneOccurrence()
    {
        Run run = Admit();
        run = store.Next()!.Value.Run;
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
                store.StageToolApproval(run.RunId, "visit", "agent", tool, arguments, question);
                store.WaitQuestions(store.Get("owner", run.RunId), ["visit"]);
                Assert.Equal(
                    question,
                    Assert.Single(
                    store.Interactions(
                    "owner"),
                    i => i.State == "pending").InteractionId);
                store.Respond("owner", question, "approve", 1, "answer-" + index);
                Assert.Equal("visit", store.ResolvedVisit(run.RunId, ["visit"]));
                using var operation = new OperationScope(
                    run.RunId,
                    "visit",
                    CancellationToken.None);
                string call = store.BeginLocalCall(run.RunId, "approved");
                using (new ToolInvocationScope(index == 1 ? "operation-0" : "unrelated"))
                    Assert.Throws<InvalidOperationException>(
                        () => store.ConsumeToolApproval(
                        run.RunId,
                        call,
                        tool,
                        arguments));
                using (new ToolInvocationScope(
                    question))
                    store.ConsumeToolApproval(
                                        run.RunId,
                                        call,
                                        tool,
                                        arguments);
                store.EndLocalCall(run.RunId, call, true);
                Assert.Null(store.ResolvedVisit(run.RunId, ["visit"]));
            }
            Assert.Equal(2, store.Interactions("owner").Count);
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
        run = store.Next()!.Value.Run;
        store.Observe(run, "suspended");
        Assert.Throws<InvalidOperationException>(() => store.Reserve(run.RunId, 2, 2));
        Assert.Throws<InvalidOperationException>(() => store.BeginLocalCall(run.RunId));
        using (new OperationScope(run.RunId, "visit", CancellationToken.None))
        {
            string attempt = store.Reserve(run.RunId, 2, 2);
            Assert.Throws<InvalidOperationException>(() => store.Reserve(run.RunId, 2, 2));
            Assert.True(store.Accounting.Settle(run.RunId, attempt, 1, 1));
            string call = store.BeginLocalCall(run.RunId);
            store.EndLocalCall(run.RunId, call, true);
        }
        Assert.Throws<InvalidOperationException>(() => store.BeginLocalCall(run.RunId));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        using (new OperationScope(run.RunId, "visit", cancelled.Token))
            Assert.Throws<InvalidOperationException>(() => store.BeginLocalCall(run.RunId));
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
        store.Next();
        store.Catalog.Secrets.Register("private-key");
        store.Catalog.Secrets.Register("key-with-\"-quote");
        const string prompt = "\nRead <example> & respond.\n  Keep whitespace.";
        string attempt = store.Accounting.Reserve(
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
            store.ModelEvidence(
            "owner",
            run,
            attempt,
            "request").Value);
        Assert.Equal("Use [redacted]", parts[0].GetProperty("text").GetString());
        Assert.Equal(prompt, parts[1].GetProperty("text").GetString());
        Assert.Equal("[redacted]", parts[2].GetProperty("data").GetProperty("result").GetString());
        Assert.Throws<ApiError>(() => store.ModelEvidence("other", run, attempt, "request"));
        Assert.Throws<ApiError>(() => store.ModelInvocations("other", run));
        Assert.Throws<ApiError>(
            () => store.ModelEvidence(
            "owner",
            Admit(
            "other").RunId,
            attempt,
            "request"));
        Assert.DoesNotContain(
            "example",
            JsonSerializer.Serialize(
            store.ModelInvocations(
            "owner",
            run)));
    }

    /// <summary>Checks that publish failure rolls back revision history.</summary>
    [Fact]
    public void PublishRollsBackHistoryWhenDraftRevisionChanged()
    {
        IWorkflowDefinitions definitions = store.Definitions;
        JsonElement design = JsonSerializer.SerializeToElement(new { name = "test" });
        WorkflowDraft stale = definitions.SaveDraft("demo", 0, null, design);
        WorkflowDraft latest = definitions.SaveDraft("demo", stale.Revision, null, design);
        var file = new DefinitionFile("demo", "v1", "{}", "demo.json");
        Assert.Throws<ApiError>(() => definitions.PublishDraft(file, stale));
        Assert.Empty(definitions.Files());
        Assert.Empty(definitions.HistoryVersions("demo"));
        Assert.Equal(latest.Revision, definitions.Draft("demo")!.Revision);
        Assert.Equal(file.Version, definitions.PublishDraft(file, latest).Basis);
        Assert.Equal(
            new WorkflowFileReference(
            file.Id,
            file.Version,
            file.Path),
            Assert.Single(
            definitions.Files()));
        Assert.Equal(file.Body, definitions.RevisionBody(file.Version));
    }

    /// <summary>Checks callable lookup for inactive and preview revisions.</summary>
    [Fact]
    public void CallableRevisionIndexIncludesInactiveAndPreviewContracts()
    {
        IWorkflowDefinitions definitions = store.Definitions;
        const string body = """{"design":{"callable":{}}}""";
        definitions.RecordDefinition(new("demo", "v1", body, "demo.json"), true);
        definitions.RecordDefinition(new("demo", "v2", "{}", "demo.json"), true);
        definitions.RecordDefinition(new("demo", "preview", body, "demo.json"), false);
        Assert.Equal(new[] { "preview", "v1" }, definitions.CallableRevisions().Order());
        Assert.True(definitions.IsPublished("demo", "v1"));
        Assert.False(definitions.IsPublished("demo", "preview"));
    }

    /// <summary>Checks that concurrent attempts cannot double-reserve capacity.</summary>
    [Fact]
    public async Task ConcurrentAttemptsNeverReserveTheSameRemainingCapacity()
    {
        using var store = new RunStore(
            Path.Combine(dir.FullName, "concurrent.db"),
            new ExecutionLimits(CumulativeInput: 65536, ReuseSettledReservations: false));
        string id = store
            .Admit("owner", new("echo", "orux-echo-v1", "hello", "test", null, "test"))
            .RunId;
        store.Next();
        int[] calls = await Task.WhenAll(
            Enumerable.Range(0, 32).Select(
            _ => Task.Run(
            () =>
        {
            try
            {
                string key = store.Reserve(id, 16384, 256);
                Assert.True(store.Settle(id, key, 16, 4, 3, 2));
                return 1;
            }
            catch (InvalidOperationException)
            {
                return 0;
            }
        })));
        Assert.InRange(calls.Sum(), 1, 4);
        Usage usage = store.GetUsage("owner", id);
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
        store.Next();
        string attempt = store.Reserve(run.RunId, 20, 10);
        Assert.True(store.Settle(run.RunId, attempt, 12, 3));
        Assert.True(store.Settle(run.RunId, attempt, 12, 3));
        Assert.Throws<InvalidOperationException>(() => store.Settle(run.RunId, attempt, 11, 3));
        Assert.Equal(
            "settled",
            Assert.Single(
            store.ModelInvocations(
            "owner",
            run.RunId).Items).Status);
        Assert.Equal(12, store.GetUsage("owner", run.RunId).ReportedInput);
    }

    /// <summary>Checks that reported usage takes precedence over estimates.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EstimateOverrunIsChargedEvenWithoutRefunds(bool reuse)
    {
        using var db = new RunStore(
            Path.Combine(dir.FullName, "estimate.db"),
            new ExecutionLimits(CumulativeInput: 500, ReuseSettledReservations: reuse));
        string id = db.Admit(
            "owner",
            new("echo", "orux-echo-v1", "hello", "test", null, "test")).RunId;
        db.Next();
        string attempt = db.Reserve(id, 80, 10);
        Assert.True(db.Settle(id, attempt, 400, 1, estimatedInput: true));
        Assert.True(db.Settle(id, attempt, 400, 1, estimatedInput: true));
        Assert.Equal(
            "input_budget_limit",
            Assert.Throws<InvalidOperationException>(() => db.Reserve(id, 101, 10)).Message);
        string last = db.Reserve(id, 100, 10);
        Assert.True(db.Settle(id, last, 110, 1, estimatedInput: true));
        Assert.Equal(510, db.GetUsage("owner", id).ReportedInput);
        Assert.Equal(0, db.GetUsage("owner", id).Unsettled);
        Assert.Equal(
            "input_budget_limit",
            Assert.Throws<InvalidOperationException>(() => db.Reserve(id, 1, 1)).Message);
    }

    /// <summary>Checks that only confirmed usage releases reserved capacity.</summary>
    [Fact]
    public void DefaultsReuseOnlyConfirmedCapacityAcrossRepeatedTurns()
    {
        string run = Admit().RunId;
        store.Next();
        for (int i = 0;
i < 12;
i++)
        {
            string attempt = store.Reserve(run, 50000, 2048);
            Assert.True(store.Settle(run, attempt, 1000, 12));
        }
        Assert.Equal(12000, store.GetUsage("owner", run).ReportedInput);
        Assert.Equal(
            "provider_call_limit",
            Assert.Throws<InvalidOperationException>(() => store.Reserve(run, 1, 1)).Message);
    }

    /// <summary>Checks that a budget overshoot blocks further attempts.</summary>
    [Fact]
    public void OvershootBlocksSubsequentProviderAttempts()
    {
        string id = Admit().RunId;
        store.Next();
        string attempt = store.Reserve(id, 50, 15);
        Assert.False(store.Settle(id, attempt, 51, 14));
        Assert.Throws<InvalidOperationException>(() => store.Reserve(id, 50, 15));
        Assert.Equal(1, store.GetUsage("owner", id).Unsettled);
    }

    /// <summary>Checks idempotency when the default workflow changes.</summary>
    [Fact]
    public void IdenticalPayloadStillResolvesAfterDefaultChanges()
    {
        store.SetDefault("owner", "echo");
        using JsonDocument doc = JsonDocument.Parse(
            """{"input":{"prompt":"test"},"idempotencyKey":"abc"}""");
        Submission Parse() => Submission.Parse(doc.RootElement, null, null, store, "owner");
        Run run = store.Admit("owner", Parse());
        store.SetDefault("owner", "confirm");
        Assert.Equal(run.RunId, store.Admit("owner", Parse()).RunId);
        Assert.Throws<ApiError>(() => store.Get("another", run.RunId));
    }

    /// <summary>Checks occurrence pagination without replaying events.</summary>
    [Fact]
    public void RecordPaginationPreservesOccurrencesWithoutEventReplay()
    {
        string id = Admit().RunId;
        for (int i = 0;
i < 140;
i++)
            store.RecordActivity(
                        id,
                        "activity",
                        i.ToString(),
                        "activity.completed");
        RecordPage<ActivityOccurrence> first = store.Occurrences("owner", id, limit: 100);
        Assert.Equal(100, first.Items.Count);
        Assert.Equal(40, store.Occurrences("owner", id, first.NextCursor, 100).Items.Count);
        Assert.True(store.RecordChange("owner", id).Revision >= 140);
    }

    /// <summary>Checks that a decision and cancellation cannot both win.</summary>
    [Fact]
    public void DecisionAndCancelHaveOneWinner()
    {
        string id = Admit().RunId;
        Run run = store.Next()!.Value.Run;
        store.StageQuestion(
            id,
            "question",
            "confirm",
            "Confirmation",
            "Confirm",
            "Approve?",
            ["approve", "reject"]);
        store.WaitQuestions(run, ["question"]);
        Decision i = store.Interactions("owner").Single();
        store.Cancel("owner", id);
        Assert.Throws<ApiError>(
            () => store.Respond(
            "owner",
            i.InteractionId,
            "approve",
            1,
            "decision"));
        Assert.Equal("cancelled", store.Interactions("owner").Single().State);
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
        Assert.Empty(store.List("owner"));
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
        using (var original = new RunStore(path))
            id = original.Admit("owner", request).RunId;
        using var reopened = new RunStore(path);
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
        using var bounded = new RunStore(Path.Combine(dir.FullName, "bounded.db"), databaseMiB: 1);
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
                Assert.Null(bounded.Prior("owner", key, key));
                break;
            }
        }
        Assert.InRange(admitted, 1, 255);
        Assert.Equal(first!.RunId, bounded.Prior("owner", "request-0", "request-0")!.RunId);
        Assert.Equal("queued", bounded.Execution("owner", first.RunId).Status);
    }

    /// <summary>Checks that startup cannot silently abandon work under another identity.</summary>
    [Fact]
    public void InstanceRejectsForeignLedgerBeforeDispatch()
    {
        string path = Path.Combine(dir.FullName, "previous.db");
        using (var prior = new RunStore(path))
            prior.Admit("previous", new("echo", "orux-echo-v1", "hello", "key", null, "key"));

        var catalog = new Catalog();
        catalog.Access.Configure("local", null);
        Assert.Throws<InvalidDataException>(() => new RunStore(path, catalog: catalog));
        using var original = new RunStore(path);
        Assert.Equal("queued", original.List("previous").Single().State);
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
        using (var first = new RunStore(path))
            initial = first.Admit("owner", submitted);
        using var recovered = new RunStore(path);
        Assert.Equal(initial.RunId, recovered.Admit("owner", submitted).RunId);
        Assert.Equal(initial.RunId, recovered.Next()!.Value.Run.RunId);
        Assert.Null(recovered.Next());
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
        using (var first = new RunStore(path, catalog: firstCatalog))
            run = first.Admit("owner", new("echo", "orux-echo-v2", "hello", "key", null, "key"));

        var nextCatalog = new Catalog();
        nextCatalog.AddResource(new("provider", "first", 1, "v1", ""));
        nextCatalog.AddResource(new("provider", "second", 1, "v1", ""));
        nextCatalog.SealPolicy(null, new());
        using var recovered = new RunStore(path, catalog: nextCatalog);
        Assert.True(recovered.PolicyCurrent(run));
        recovered.DemandResource(run.RunId, "provider", "first");
        Assert.Throws<InvalidOperationException>(
            () => recovered.DemandResource(run.RunId, "provider", "second"));
        Run next = recovered.Admit(
            "owner",
            new("echo", "orux-echo-v2", "hello", "next", null, "next"));
        recovered.DemandResource(next.RunId, "provider", "second");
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
        using (var first = new RunStore(path, catalog: firstCatalog))
            run = first.Admit("owner", new("echo", "orux-echo-v2", "hello", "key", null, "key"));

        var changedCatalog = new Catalog();
        changedCatalog.AddResource(new("provider", "first", 1, "v2", ""));
        changedCatalog.SealPolicy(null, new());
        using var recovered = new RunStore(path, catalog: changedCatalog);
        Assert.False(recovered.PolicyCurrent(run));
        Assert.Throws<InvalidOperationException>(
            () => recovered.DemandResource(run.RunId, "provider", "first"));
    }

    /// <summary>Changes to grants do not expand a run's admitted providers.</summary>
    [Fact]
    public void ProviderSnapshotRespectsChangingGrants()
    {
        var catalog = new Catalog();
        catalog.AddResource(new("provider", "first", 1, "v1", ""));
        catalog.AddResource(new("provider", "second", 1, "v1", ""));
        catalog.Access.Configure("owner", new HashSet<string> { "provider/first" });
        using var ledger = new RunStore(Path.Combine(dir.FullName, "grants.db"), catalog: catalog);
        Run run = ledger.Admit("owner", new("echo", "orux-echo-v2", "hello", "key", null, "key"));

        catalog.Access.Configure("owner", new HashSet<string> { "provider/second" });
        Assert.Throws<InvalidOperationException>(
            () => ledger.DemandResource(run.RunId, "provider", "first"));
        Assert.Throws<InvalidOperationException>(
            () => ledger.DemandResource(run.RunId, "provider", "second"));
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
        using (var original = new RunStore(path, catalog: originalCatalog))
            run = original.Admit("owner", new("echo", "orux-echo-v2", "hello", "key", null, "key"));

        var changedCatalog = new Catalog();
        changedCatalog.AddResource(new("tool", "first", 1, "v2", ""));
        changedCatalog.SealPolicy(null, new());
        using var changed = new RunStore(path, catalog: changedCatalog);
        Assert.False(changed.PolicyCurrent(run));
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
        using (var original = new RunStore(path, catalog: originalCatalog))
            run = original.Admit("owner", new("echo", "orux-echo-v2", "hello", "key", null, "key"));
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
        using (var changed = new RunStore(path, catalog: changedCatalog))
        {
            Assert.False(changed.PolicyCurrent(run));
            Assert.Throws<InvalidOperationException>(
                () => changed.DemandResource(run.RunId, "provider", "second"));
        }
        using (var unchanged = new RunStore(path, catalog: originalCatalog))
            Assert.False(unchanged.PolicyCurrent(run));
    }

    /// <summary>Checks that an obsolete database requires a reset.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public void ObsoleteDevelopmentDatabaseRequiresExplicitReset(int version)
    {
        string path = Path.Combine(dir.FullName, "old.db");
        using (var old = new SqliteConnection("Data Source=" + path))
        {
            old.Open();
            using SqliteCommand command = old.CreateCommand();
            command.CommandText = $"PRAGMA user_version={version}";
            command.ExecuteNonQuery();
        }
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => new RunStore(path));
        Assert.Contains("Reset Orux state", error.Message);
    }

    /// <summary>Checks that local calls debit the same tool budget.</summary>
    [Fact]
    public void DuplicateLocalCallsShareOneToolBudget()
    {
        using var db = new RunStore(
            Path.Combine(
            dir.FullName,
            "limit.db"),
            new ExecutionLimits(
            Tools: 1));
        Run run = db.Admit("owner", new Submission("echo", "orux-echo-v1", "x", "key", null, "fp"));
        db.Next();
        string call = db.BeginLocalCall(run.RunId);
        db.EndLocalCall(run.RunId, call, true);
        Assert.Throws<InvalidOperationException>(() => db.BeginLocalCall(run.RunId));
        Assert.Throws<InvalidOperationException>(() => db.ServiceName(run.RunId));
    }

    /// <summary>Checks decision expiry without waiting for the sweep.</summary>
    [Fact]
    public void DecisionExpiryIsCheckedBeforeTheWorkerSweep()
    {
        string id = Admit().RunId;
        store.StageQuestion(
            id,
            "question",
            "confirm",
            "Confirmation",
            "Confirm",
            "Approve?",
            ["approve", "reject"]);
        store.WaitQuestions(store.Next()!.Value.Run, ["question"]);
        using var connection = new SqliteConnection(
            "Data Source=" + Path.Combine(
            dir.FullName,
            "store.db"));
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            "UPDATE block_questions SET expires='2000-01-01T00:00:00.0000000+00:00'";
        command.ExecuteNonQuery();
        Decision i = store.Interactions("owner").Single();
        Assert.Throws<ApiError>(
            () => store.Respond(
            "owner",
            i.InteractionId,
            "approve",
            1,
            "late"));
        store.Release(id);
        Assert.Equal("cancelling", store.Next()!.Value.Run.State);
        Assert.Equal("expired", store.Interactions("owner").Single().State);
    }

    /// <summary>Checks resource and redaction isolation between hosts.</summary>
    [Fact]
    public void HostsKeepResourcesAndRedactionIsolated()
    {
        using var other = new RunStore(Path.Combine(dir.FullName, "other.db"));
        store.Catalog.AddResource(new("test", "private", 1, "v1", ""));
        store.Catalog.Secrets.Register("first-host-secret");
        Assert.Empty(other.Catalog.Resources);
        using JsonDocument doc = JsonDocument.Parse(
            """{"workflow":"echo","input":{"prompt":"first-host-secret"},"idempotencyKey":"k"}""");
        Assert.Throws<ApiError>(() => Submission.Parse(doc.RootElement, null, null, store, "same"));
        Assert.Equal(
            "first-host-secret",
            Submission.Parse(
            doc.RootElement,
            null,
            null,
            other,
            "same").Prompt);
    }

    /// <summary>Checks rollback of checkpoint data on a terminal write fault.</summary>
    [Fact]
    public void TerminalRecordFaultRollsBackCheckpointAndRevision()
    {
        RunSession session = store.CreateSession("owner", "echo");
        Run admitted = store.Admit(
            "owner",
            new(
            "echo",
            session.WorkflowVersion!,
            "hello",
            "key",
            session.SessionId,
            "fp"));
        Run run = store.Next()!.Value.Run;
        store.StageCheckpoint(run.RunId, "agent", "binding", "saved");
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
            () => store.Observe(run, "completed", JsonSerializer.SerializeToElement("hello")));
        Assert.Equal(0, store.Session("owner", session.SessionId).Revision);
        Assert.Equal(
            "saved",
            store.Checkpoint(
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
        store.Observe(run, "completed", JsonSerializer.SerializeToElement("hello"));

        Assert.Equal(1, store.Session("owner", session.SessionId).Revision);
        Assert.Equal("saved", store.Checkpoint(run.RunId, "agent", "binding"));
        store.Observe(run, "completed", JsonSerializer.SerializeToElement("hello"));
        store.Release(run.RunId);
        store.Release(run.RunId);
        Assert.Equal(1, store.Session("owner", session.SessionId).Revision);
        // Released snapshots are reclaimed. Verify publication through a fresh checkout.
        store.Admit(
            "owner",
            new("echo", session.WorkflowVersion!, "hello", "next", session.SessionId, "next"));
        Run next = store.Next()!.Value.Run;
        Assert.Equal("saved", store.Checkpoint(next.RunId, "agent", "binding"));
    }

    /// <summary>Checks that a stale suspension cannot discard a completion wakeup.</summary>
    [Fact]
    public void NativeCompletionWakeupSurvivesAnOlderDispatcherSuspension()
    {
        Admit();
        Run run = store.Next()!.Value.Run;
        store.ResumeOperation(run.RunId);
        store.WaitQuestions(run, []);
        Assert.Equal("resuming", store.Get("owner", run.RunId).State);
        store.Release(run.RunId);
        Run resumed = store.Next()!.Value.Run;
        store.Observe(resumed, "completed", JsonSerializer.SerializeToElement("done"));
        store.ResumeOperation(run.RunId);
        Assert.Equal("completed", store.Get("owner", run.RunId).State);
    }

    /// <summary>Checks that agent checkpoints remain distinct and commit together.</summary>
    [Fact]
    public void AgentCheckpointsAreIndependentAndCommitTogether()
    {
        RunSession session = store.CreateSession("owner", "echo");
        store.Admit(
            "owner",
            new(
            "echo",
            session.WorkflowVersion!,
            "hello",
            "first",
            session.SessionId,
            "fp"));
        Run run = store.Next()!.Value.Run;
        Parallel.Invoke(
            () => store.StageCheckpoint(run.RunId, "agent-a", "provider-a", "first"),
            () => store.StageCheckpoint(run.RunId, "agent-b", "provider-b", "second"));
        Assert.Equal("first", store.Checkpoint(run.RunId, "agent-a", "provider-a"));
        Assert.Equal("second", store.Checkpoint(run.RunId, "agent-b", "provider-b"));
        Assert.Throws<InvalidDataException>(
            () => store.Checkpoint(
            run.RunId,
            "agent-a",
            "changed"));
        store.Observe(run, "completed", JsonSerializer.SerializeToElement("hello"));
        store.Release(run.RunId);
        Run next = store.Admit(
            "owner",
            new(
            "echo",
            session.WorkflowVersion!,
            "again",
            "second",
            session.SessionId,
            "fp"));
        Assert.Equal(next.RunId, store.Next()!.Value.Run.RunId);
        Assert.Equal("first", store.Checkpoint(next.RunId, "agent-a", "provider-a"));
        Assert.Equal("second", store.Checkpoint(next.RunId, "agent-b", "provider-b"));
        Assert.Null(store.Checkpoint(next.RunId, "another-agent", "provider-a"));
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
