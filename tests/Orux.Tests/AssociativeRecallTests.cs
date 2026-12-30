using Orux.Application;
using Orux.Application.LearningCommands;
using Orux.Application.DiscoveryCommands;
using Orux.Application.DocumentQueries;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Orux.Hosting;
using Orux.Workflows;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Tests learning and recall without inference.</summary>
public sealed class AssociativeRecallTests : IDisposable
{
    /// <summary>Checks relative swing and insufficient observations.</summary>
    [Fact]
    public void HistoricalSpread()
    {
        Assert.Null(EffortComparison.Variation([]));
        Assert.Null(EffortComparison.Variation([12]));
        Assert.Null(EffortComparison.Variation([0, 0]));
        Assert.Equal(0d, EffortComparison.Variation([4, 4]));
        Assert.Equal(0.5d, EffortComparison.Variation([10, 20, 30]));
    }

    /// <summary>Reject incomplete reflections before recording learning.</summary>
    [Fact]
    public void MissingReflectionFieldsRejectTheReplacement()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        BrainReceipt item = Start(store, "reflection");
        Replacement replacement = JsonSerializer.Deserialize<Replacement>("{}")!;
        ApiError error = Assert.Throws<ApiError>(() =>
            store.Commands.Send<CommitLearningCommand, StoredDocument[]>(
                new(item, [], replacement, null, null)).Require());
        Assert.Equal(422, error.Status);
        Assert.Equal("invalid_representation", error.Message);
    }

    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory();
    private string Path => System.IO.Path.Combine(root.FullName, "brain.db");

    /// <inheritdoc/>
    public void Dispose() => root.Delete(true);

    private BrainReceipt Start(ApplicationRuntime store, string id, int limit = 10)
    {
        string run =
            store.Admit("local", new("echo", "orux-echo-v1", "hi", id, null, id)).RunId;
        using var db = new SqliteConnection($"Data Source={Path};Pooling=False");
        db.Open();
        using SqliteCommand command = db.CreateCommand();
        command.CommandText = """
            INSERT OR REPLACE INTO brain_config VALUES(1,$config);
            INSERT INTO brain_inbox(event,thread,message,remember,created,state,run)
            VALUES($event,'work','release',1,datetime('now'),'running',$run);
            INSERT INTO focus_pins(event,focus,objective) VALUES($event,'work','release');
            """;
        BrainRevision revision = new("echo", "orux-echo-v1", "session");
        string config = JsonSerializer.Serialize(
            new
            {
                Settings = new BrainSettings("agent", "work", "test", null, 4, limit),
                Active = revision,
                Default = revision,
            });
        command.Parameters.AddWithValue("$config", config);
        command.Parameters.AddWithValue("$event", id);
        command.Parameters.AddWithValue("$run", run);
        command.ExecuteNonQuery();
        return new(id, "work", "release", "running", run, null, null, []);
    }

    /// <summary>Checks the active command and its expiry without a socket.</summary>
    [Fact]
    public void CommandAccessEndsWithTheShellCall()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        string run = Start(store, "scope").RunId!;
        using var db = new SqliteConnection($"Data Source={Path};Pooling=False");
        db.Open();
        using SqliteCommand sql = db.CreateCommand();
        sql.CommandText = """
            UPDATE runs SET state='running',session=$session WHERE id=$run;
            INSERT INTO brain_origins(run,event) VALUES($run,'scope');
            UPDATE sessions SET environment=':host' WHERE id=$session;
            UPDATE brain_config SET document=json_set(document,'$.Active.SessionId',
                (SELECT session FROM runs WHERE id=$run));
            INSERT INTO local_calls(id,run,intent,done,tool,started,status)
                VALUES('live',$run,1,0,'shell',datetime('now'),'running');
            """;
        RunSession session = store.Sessions.CreateSession("local", "echo");
        sql.Parameters.AddWithValue("$session", session.SessionId);
        sql.Parameters.AddWithValue("$run", run);
        sql.ExecuteNonQuery();
        using ServiceProvider shell = Runtime(store);
        ICommandRequests api = shell.GetRequiredService<ICommandRequests>();
        JsonElement request = JsonSerializer.SerializeToElement(
            new { method = "promises", @params = new { } });
        object Read(string call) =>
            api.Request(new(run, call), Orux.Tools.ShellRequests.Parse(request));
        Assert.True(api.CanConnect(run));
        Assert.Equal("[]", JsonSerializer.Serialize(Read("live")));
        Assert.Throws<InvalidOperationException>(() => Read("other"));
        sql.CommandText = """
            WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM n WHERE i<8)
            INSERT INTO brain_promises(id,thread,source,proposal,created)
                SELECT 'promise-'||i,'work',$run,'{}',datetime('now') FROM n;
            """;
        sql.ExecuteNonQuery();
        Assert.Equal(4, JsonSerializer.SerializeToElement(Read("live")).GetArrayLength());
        Assert.Equal(8, store.Queries.Get<PromisesQuery, object[]>(
            new PromisesQuery(null, 0, 100)).Require().Length);
        Assert.Throws<ApiError>(() => api.Request(new(run, "live"), new ListPromises(0, "x")));
        Assert.Throws<ApiError>(() => api.Request(new(run, "live"), new GetDocument("x", 1)));
        CheckComposition(api, run);
        sql.CommandText = "UPDATE local_calls SET done=1 WHERE id='live'";
        sql.ExecuteNonQuery();
        Assert.Throws<InvalidOperationException>(() => Read("live"));
    }

    private static void CheckComposition(ICommandRequests api, string run)
    {
        object Send(string method, object data)
        {
            JsonElement request = JsonSerializer.SerializeToElement(new { method, @params = data });
            return api.Request(new(run, "live"), Orux.Tools.ShellRequests.Parse(request));
        }

        Send(
            "predict",
            new
            {
                id = "result",
                target = "effect",
                objective = "Build",
                criteria = "Exit zero",
                prediction = "Build succeeds",
                confidence = 80,
            });
        var observation = new { id = "result", exitCode = 0 };
        Send("observe", observation);
        Send("observe", observation);
        Assert.Throws<ApiError>(() => Send("observe", new { id = "result", exitCode = 1 }));
        JsonElement workflows = JsonSerializer.SerializeToElement(Send("workflows", new { }));
        Assert.Empty(workflows.EnumerateArray());
        var task = new
        {
            workflow = "echo",
            version = "orux-echo-v1",
            key = "unapproved",
            input = new { value = "test" },
        };
        Assert.Throws<InvalidOperationException>(() => Send("delegate", task));
    }

    /// <summary>Rejects operator methods and forged shell authority.</summary>
    [Theory]
    [InlineData("run/submit", "{}")]
    [InlineData("brain/permit", "{}")]
    [InlineData("search", "{\"query\":\"x\",\"runId\":\"other\"}")]
    [InlineData("promises", "{\"id\":\"x\"}")]
    [InlineData("document", "{\"id\":\"x\",\"revision\":1}")]
    [InlineData("observe", "{\"id\":\"x\",\"exitCode\":0,\"callId\":\"other\"}")]
    public void RejectShellEscalation(string method, string json)
    {
        JsonElement request = JsonSerializer.SerializeToElement(
            new { method, @params = JsonSerializer.Deserialize<JsonElement>(json) });
        Assert.Throws<ApiError>(() => Orux.Tools.ShellRequests.Parse(request));
    }

    private static Discovery Procedure(string cue = "Use local settings", bool dormant = false) =>
        new(
            CueIndex.ProcedureMemory,
            1,
            JsonSerializer.SerializeToElement(
                new
                {
                    scope = "project",
                    cue,
                    associations = new[] { "Example build", "compile" },
                    guidance = "Detailed explanation about unrelated topics.",
                    expectation = "A successful build",
                    reconsiderWhen = "Configuration changes",
                    dormant,
                }));

    private static StoredDocument Save(
        ApplicationRuntime store, BrainReceipt item, Discovery change) =>
        Assert.IsType<StoredDocument>(
            store.Commands.Send<PersonalChangeCommand, object>(
                new(item, Guid.NewGuid().ToString("N"), change, null)).Require());

    /// <summary>Restores a cue without granting edit authority.</summary>
    [Fact]
    public void CueIsNotARead()
    {
        StoredDocument doc;
        using (ApplicationRuntime store = SqliteDatabase.Open(Path))
            doc = Save(store, Start(store, "first"), Procedure());
        using ApplicationRuntime next = SqliteDatabase.Open(Path);
        BrainReceipt later = Start(next, "later");
        Assert.Empty(next.Memory.Reminders(later, "unrelated compiler example", 4096));
        Assert.Empty(next.Memory.Reminders(later, "compile", 20));
        ReminderSelection.Reminder cue =
            Assert.Single(next.Memory.Reminders(later, "Run EXAMPLE-build.", 4096));
        Assert.Equal(doc.Id, cue.Id);
        Assert.Equal("Use local settings", cue.Cue);
        Assert.Equal("A successful build", cue.Expectation);
        Assert.Equal("Configuration changes", cue.ReconsiderWhen);
        Assert.DoesNotContain("explanation", JsonSerializer.Serialize(cue));
        Assert.Empty(next.Memory.Reminders(later, "compile", 4096));
        Discovery update = Procedure("Use new settings") with { Id = doc.Id, ExpectedRevision = 1 };
        ApiError denied = Assert.Throws<ApiError>(() => Save(next, later, update));
        Assert.Equal("document_conflict", denied.Message);
        DocumentMatches matches = next.Queries.Get<SearchDocumentsQuery, DocumentMatches>(
            new("local", new(doc.Id, true, null, null, null, false))).Require();
        using ServiceProvider runtime = Runtime(next);
        runtime.GetRequiredService<BrainStimulus>().RecallStimulus(
            later,
            doc.Id,
            matches,
            next.Queries.Get<InstalledSettingsQuery, BrainSettings>(
                new InstalledSettingsQuery()).Require(),
            retrieve: true);
        Assert.Equal(2L, Save(next, later, update).Revision);
        BrainReceipt third = Start(next, "third");
        ReminderSelection.Reminder revised =
            Assert.Single(next.Memory.Reminders(third, "compile", 4096));
        Assert.Equal("Use new settings", revised.Cue);
        Assert.True(next.Commands.Send<ForgetDocumentCommand, bool>(
            new ForgetDocumentCommand("local", doc.Id, 2)).Require());
        Assert.Empty(next.Memory.Reminders(Start(next, "last"), "compile", 4096));
    }

    /// <summary>Checks profile, recall and integration restrictions.</summary>
    [Fact]
    public void ScopeAndAuthority()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        BrainReceipt author = Start(store, "first");
        Save(store, author, Procedure());
        Save(store, author, Procedure("dormant", true));
        var host = new
        {
            cue = "Only on Host",
            scope = "local",
            associations = new[] { "compile" },
            profile = "host"
        };
        Save(
            store,
            author,
            new(CueIndex.MemoryCue, 1, JsonSerializer.SerializeToElement(host)));
        Assert.Empty(store.Memory.Reminders(Start(store, "off", 0), "compile", 4096));
        Assert.Empty(store.Memory.Reminders(Start(store, "@integration message"), "compile", 4096));
        Assert.Single(store.Memory.Reminders(Start(store, "local"), "compile", 4096));
    }

    /// <summary>Bounds total cue cost and suppresses disputed cues.</summary>
    [Fact]
    public void CostAndContradiction()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        BrainReceipt author = Start(store, "first");
        StoredDocument prior = Save(store, author, Procedure());
        for (int i = 0;
i < 10;
i++)
        {
            string topic = i < 5 ? "first" : "second";
            var payload = new
            {
                cue = new string('a', 120) + i,
                scope = topic,
                associations = new[] { topic }
            };
            Save(
                store,
                author,
                new(CueIndex.MemoryCue, 1, JsonSerializer.SerializeToElement(payload)));
        }
        Discovery correction = Procedure("replacement") with
        {
            Links = [new("contradicts", prior.Id)],
        };
        Save(store, author, correction);
        BrainReceipt later = Start(store, "later");
        List<ReminderSelection.Reminder> first = store.Memory.Reminders(later, "first", 4096);
        List<ReminderSelection.Reminder> second = store.Memory.Reminders(later, "second", 4096);
        Assert.NotEmpty(first);
        Assert.True(Capacity.SerializedSize(first) + Capacity.SerializedSize(second) <= 1024);
        BrainReceipt fresh = Start(store, "new");
        ReminderSelection.Reminder cue = Assert.Single(
            store.Memory.Reminders(fresh, "compile", 4096));
        Assert.Equal("replacement", cue.Cue);
    }

    /// <summary>Rolls back invalid memories and receipts.</summary>
    [Fact]
    public void RejectIncompleteProcedure()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        BrainReceipt item = Start(store, "author");
        var incomplete = new { scope = "site", cue = "release", associations = new[] { "build" } };
        JsonElement payload = JsonSerializer.SerializeToElement(incomplete);
        Discovery invalid = new(CueIndex.ProcedureMemory, 1, payload);
        ApiError error = Assert.Throws<ApiError>(
            () => store.Commands.Send<PersonalChangeCommand, object>(
                new PersonalChangeCommand(item, "same", invalid, null)).Require());
        Assert.Equal("invalid_memory_payload", error.Message);
        _ = store.Commands.Send<PersonalChangeCommand, object>(
            new PersonalChangeCommand(item, "same", Procedure(), null)).Require();
        Assert.Empty(store.Memory.Reminders(Start(store, "later"), "build", 4096));
    }

    /// <summary>Replaces associations and retains history.</summary>
    [Fact]
    public void ChangeAssociations()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        BrainReceipt item = Start(store, "author");
        StoredDocument old = Save(store, item, Procedure());
        JsonElement payload = JsonSerializer.SerializeToElement(
            new
            {
                scope = "other",
                cue = "Run checks",
                associations = new[] { "check" },
                guidance = "Details",
                expectation = "Tests pass",
                reconsiderWhen = "New target",
            });
        Discovery update = new(old.Name, 1, payload, Id: old.Id, ExpectedRevision: old.Revision);
        Save(store, item, update);
        BrainReceipt later = Start(store, "later");
        Assert.Empty(store.Memory.Reminders(later, "compile", 4096));
        Assert.Equal(2L, Assert.Single(store.Memory.Reminders(later, "check", 4096)).Revision);
        Assert.Equal(1L, store.Documents.ReadDocument("local", old.Id, 1).Revision);
    }

    /// <summary>Discovery can compare earlier selections with retained observations.</summary>
    [Fact]
    public void DiscoverySeesOriginalSelection()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        StoredDocument doc = Save(store, Start(store, "author"), Procedure());
        BrainReceipt task = Start(store, "task");
        Assert.Single(store.Memory.Reminders(task, "compile", 4096));
        BrainReceipt review = Start(store, " discovery item");
        using var db = new SqliteConnection($"Data Source={Path};Pooling=False");
        db.Open();
        using SqliteCommand command = db.CreateCommand();
        command.CommandText = """
            UPDATE brain_inbox SET state='handled',reply='ok' WHERE event='task';
            INSERT INTO focus_episodes(event,focus,seq,detail) VALUES('task','work',1,1);
            INSERT INTO discovery_items(id,origin,reason,created,due,run,state,revision,reference)
            VALUES('item','task','experience',0,0,$run,'running',0,'');
            UPDATE brain_inbox SET state='discovering',message='item' WHERE run=$run;
            """;
        command.Parameters.AddWithValue("$run", review.RunId);
        command.ExecuteNonQuery();
        JsonElement view = JsonSerializer.SerializeToElement(
            store.Commands.Send<DiscoveryViewCommand, object>(
                new DiscoveryViewCommand(review)).Require());
        JsonElement prior = Assert.Single(view.GetProperty("selectedReminders").EnumerateArray());
        Assert.Equal(doc.Id, prior.GetProperty("id").GetString());
        Assert.Single(store.Memory.Reminders(review, "compile", 4096));
    }

    /// <summary>Uses the actual Encode, Orient and Attend activities across subjects.</summary>
    [Fact]
    public async Task RemindersReachReasoning()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        using ServiceProvider services = Runtime(store);
        using WorkflowLibrary library = new(
            services.GetRequiredService<IServiceScopeFactory>(),
            store.Definitions,
            store.Sessions,
            new(root.FullName),
            store.Catalog,
            services.GetRequiredService<IManagedPublications>());
        using DocumentEmbeddings embeddings = new(
            store.Commands,
            store.Queries,
            store.Catalog,
            new ConfigurationBuilder().Build());
        var registrations = new ServiceCollection();
        registrations.AddSingleton(store);
        registrations.AddSingleton(store.Catalog);
        registrations.AddSingleton(store.Admission);
        registrations.AddSingleton(embeddings);
        registrations.AddSingleton(library);
        registrations.AddSingleton<DocumentRequests>();
        registrations.AddOruxApplication();
        RecordServices.Register(registrations);
        using ServiceProvider provider = registrations.BuildServiceProvider();
        RecordOperations records = provider.GetRequiredService<RecordOperations>();
        string author = Start(store, "author").RunId!;
        string input = """
            {"name":"orux.procedure","version":1,"payload":{"scope":"test",
            "associations":["release"],"cue":"Use profile A","guidance":"Long description.",
            "expectation":"Success","reconsiderWhen":"Settings change"}}
            """;
        string mixed = input.Replace("{\"name\"", "{\"finding\":\"x\",\"name\"");
        string rejected = await records.Execute(author, "encode", "", mixed, default);
        Assert.Contains("invalid_learning_shape", rejected);
        Assert.Contains("payloadSchema", rejected);
        string incomplete = input.Replace("reconsiderWhen", "unexpected");
        string invalid = await records.Execute(author, "encode", "", incomplete, default);
        Assert.Contains("invalid_memory_payload", invalid);
        Assert.Contains("reconsiderWhen", invalid);
        string result = await records.Execute(author, "encode", "", input, default);
        Assert.Contains("orux.procedure", result);
        Save(
            store,
            store.Queries.Get<
                ActivationQuery,
                (BrainReceipt Item, BrainSettings Settings, bool External)>(
                    new ActivationQuery(author)).Require().Item,
            Procedure());
        string run = Start(store, "operator").RunId!;
        string view = await records.Execute(run, "orientSubject", "", "", default);
        Assert.Contains("Use profile A", view);
        Assert.Contains("\"expectation\":\"Success\"", view);
        Assert.Contains("\"reconsiderWhen\":\"Settings change\"", view);
        Assert.DoesNotContain("Long description", view);
        Assert.DoesNotContain("Use local settings", view);
        string context = await records.Execute(
            run,
            "attend",
            "",
            """{"contextId":"compile","objective":"release"}""",
            default);
        Assert.Contains("Use local settings", context);
        Assert.DoesNotContain("Use profile A", context);
    }

    /// <summary>Investigate a command receipt without retaining the conversation.</summary>
    /// <param name="exitCode">The recorded outcome of the command.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void CommandWithoutSubject(int exitCode)
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        BrainReceipt job = Start(store, "job");
        BrainReceipt review = Start(store, " discovery item");
        using var db = new SqliteConnection($"Data Source={Path};Pooling=False");
        db.Open();
        using SqliteCommand command = db.CreateCommand();
        command.CommandText = """
            INSERT INTO discovery_config(singleton,revision,paused,hourly) VALUES(1,'{}',1,8);
            UPDATE brain_inbox SET state='handled',reply='ok' WHERE event='job';
            """;
        command.ExecuteNonQuery();
        using ServiceProvider runtime = Runtime(store);
        DiscoveryQueue queue = runtime.GetRequiredService<DiscoveryQueue>();
        queue.OfferExperience(job, new("handled"));
        command.CommandText = "SELECT count(*) FROM discovery_items";
        Assert.Equal(0L, command.ExecuteScalar());
        command.CommandText = """
            INSERT INTO local_calls(id,run,intent,done,tool,started,status)
            VALUES('cmd',$job,1,1,'shell',datetime('now'),'completed');
            INSERT INTO process_results(call,exit_code) VALUES('cmd',$exit);
            """;
        command.Parameters.AddWithValue("$job", job.RunId);
        command.Parameters.AddWithValue("$exit", exitCode);
        command.ExecuteNonQuery();
        queue.OfferExperience(job, new("handled"));
        queue.OfferExperience(job, new("handled"));
        command.CommandText = "SELECT count(*) FROM discovery_items";
        Assert.Equal(1L, command.ExecuteScalar());
        command.CommandText = """
            UPDATE discovery_items SET id='item',run=$review,state='running';
            UPDATE brain_inbox SET state='discovering',message='item' WHERE run=$review;
            """;
        command.Parameters.AddWithValue("$review", review.RunId);
        command.ExecuteNonQuery();
        JsonElement view = JsonSerializer.SerializeToElement(
            store.Commands.Send<DiscoveryViewCommand, object>(
                new DiscoveryViewCommand(review)).Require());
        Assert.Equal(JsonValueKind.Null, view.GetProperty("Message").ValueKind);
        Assert.Equal(job.RunId, view.GetProperty("observation").GetProperty("runId").GetString());
        Assert.Empty(runtime.GetRequiredService<ConversationAttentionReader>().WorkingContexts());
        Assert.NotNull(store.Queries.Get<InvestigateQuery, object>(
            new InvestigateQuery(review, new())).Require());
        Assert.Throws<ApiError>(
            () => store.Queries.Get<InvestigateQuery, object>(
                new InvestigateQuery(review, new() { ["eventId"] = "other" })).Require());
        StoredDocument saved = Save(store, review, Procedure());
        Assert.Equal("job", Assert.Single(saved.EvidenceEvents!));
    }

    /// <summary>A small allowance keeps the cue without a partial prediction.</summary>
    [Fact]
    public void ReminderFitsWholeExpectationOrNeitherField()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        Save(store, Start(store, "source"), Procedure());
        BrainReceipt job = Start(store, "later");
        ReminderSelection.Reminder cue = Assert.Single(store.Memory.Reminders(job, "compile", 190));
        Assert.Null(cue.Expectation);
        Assert.Null(cue.ReconsiderWhen);
        Assert.Equal("Use local settings", cue.Cue);
        Assert.DoesNotContain("Expectation", JsonSerializer.Serialize(cue));
    }

    /// <summary>Only a current procedure seen in this run can inform a new forecast.</summary>
    [Fact]
    public void ForecastPinsSeenProcedure()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        BrainReceipt author = Start(store, "source");
        StoredDocument doc = Save(store, author, Procedure());
        BrainReceipt job = Start(store, "later");
        JsonElement Forecast(string id) => JsonSerializer.SerializeToElement(
            new
            {
                id,
                target = "shell",
                objective = "Compile",
                criteria = "Exit zero",
                prediction = "Local settings succeed",
                confidence = 80,
                procedure = new { id = doc.Id, revision = doc.Revision },
            });
        using ServiceProvider runtime = Runtime(store);
        PredictionRequests promises = runtime.GetRequiredService<PredictionRequests>();
        JsonElement first = Forecast("build");
        ApiError unseen =
            Assert.Throws<ApiError>(
                () => promises.Predict(new(job.RunId!), new(first)));
        Assert.Equal("procedure_unavailable", unseen.Message);
        Assert.Empty(store.Queries.Get<PromisesQuery, object[]>(
            new PromisesQuery("build", Offset: 0, Limit: 100)).Require());
        Assert.Single(store.Memory.Reminders(job, "compile", 4096));
        JsonElement receipt = JsonSerializer.SerializeToElement(
            promises.Predict(new(job.RunId!), new(first)));
        Assert.Equal("Local settings succeed", receipt.GetProperty("prediction").GetString());
        Save(store, author, Procedure("Changed") with { Id = doc.Id, ExpectedRevision = 1 });
        JsonElement stale = Forecast("retry");
        Assert.Throws<ApiError>(
            () => promises.Predict(new(job.RunId!), new(stale)));
        Assert.Empty(store.Queries.Get<PromisesQuery, object[]>(
            new PromisesQuery("retry", Offset: 0, Limit: 100)).Require());
        object promise = Assert.Single(store.Queries.Get<PromisesQuery, object[]>(
            new PromisesQuery("build", Offset: 0, Limit: 100)).Require());
        JsonElement saved = JsonSerializer.SerializeToElement(promise);
        JsonElement link = saved.GetProperty("promise").GetProperty("procedure");
        Assert.Equal(doc.Id, link.GetProperty("id").GetString());
        Assert.Equal(1L, link.GetProperty("revision").GetInt64());
    }

    /// <summary>Comparison survives replay, changed plans and restart.</summary>
    [Theory]
    [InlineData("make fast", "same")]
    [InlineData("make slow", "different")]
    public void ForecastDoesNotConstrainAdmission(string actual, string comparison)
    {
        static JsonElement Plan(string intendedCommand) => JsonSerializer.SerializeToElement(
            new
            {
                id = "plan",
                target = "shell",
                intention = "Use the fast build",
                desiredOutcome = "Finish within a minute",
                intendedCommand,
                objective = "Build",
                criteria = "Zero exit",
                prediction = "Build succeeds",
                confidence = 80,
            });

        string call;
        using (ApplicationRuntime store = SqliteDatabase.Open(Path))
        {
            string run = Start(store, "change").RunId!;
            using var db = new SqliteConnection($"Data Source={Path};Pooling=False");
            db.Open();
            using SqliteCommand command = db.CreateCommand();
            command.CommandText = """
                UPDATE runs SET state='running' WHERE id=$run;
                INSERT INTO brain_origins(run,event) VALUES($run,'change');
                """;
            command.Parameters.AddWithValue("$run", run);
            command.ExecuteNonQuery();
            using ServiceProvider runtime = Runtime(store);
            PredictionRequests promises = runtime.GetRequiredService<PredictionRequests>();
            object receipt = promises.Predict(new(run), new(Plan("make fast")));
            Assert.Contains("Use the fast build", JsonSerializer.Serialize(receipt));
            Assert.Contains("Finish within a minute", JsonSerializer.Serialize(receipt));
            call = store.Tools.BeginCommand(run, actual);
            promises.Predict(new(run), new(Plan("make fast")));
            Assert.Throws<ApiError>(
                () => promises.Predict(new(run), new(Plan("make slow"))));
            store.Tools.BeginCommand(run, "other");
        }
        using ApplicationRuntime next = SqliteDatabase.Open(Path);
        object row = Assert.Single(next.Queries.Get<PromisesQuery, object[]>(
            new PromisesQuery("plan", Offset: 0, Limit: 100)).Require());
        JsonElement action = JsonSerializer.SerializeToElement(row).GetProperty("action");
        Assert.Equal(call, action.GetProperty("callId").GetString());
        Assert.Equal(comparison, action.GetProperty("commandComparison").GetString());
        Assert.Contains("Finish within a minute", JsonSerializer.Serialize(row));
        Assert.DoesNotContain("make fast", JsonSerializer.Serialize(row));
    }

    /// <summary>A forecast can be accurate while the outcome needs improvement.</summary>
    [Fact]
    public async Task ConfirmedFrictionNeedsEvidence()
    {
        const string review = """
            {"evaluation":"confirmed","explanation":"Expected delay","improvement":true}
            """;
        (string decision, string status) = await DecisionContracts.Judgement(review, true);
        Assert.Equal("valid", status);
        BrainDisposition result = BrainDisposition.Read(decision);
        Assert.Equal("confirmed", result.Evaluation);
        Assert.Equal("improvement", result.Reason);
        const string missing = """
            {"evaluation":"unknown","explanation":"No result","improvement":true}
            """;
        Assert.Equal("invalid", (await DecisionContracts.Judgement(missing, false)).Item2);
    }

    /// <summary>Only active work with a visible procedure sees cited experience costs.</summary>
    [Fact]
    public void EffortRequiresVisibleProcedure()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        BrainReceipt source = Start(store, "before");
        StoredDocument procedure = Save(store, source, Procedure());
        using var db = new SqliteConnection($"Data Source={Path};Pooling=False");
        db.Open();
        using SqliteCommand command = db.CreateCommand();
        command.CommandText = """
            INSERT OR IGNORE INTO focus_episodes(event,focus,seq) VALUES('before','work',1);
            INSERT OR IGNORE INTO brain_origins(run,event) VALUES($run,'before');
            """;
        command.Parameters.AddWithValue("$run", source.RunId);
        command.ExecuteNonQuery();
        BrainReceipt current = Start(store, "later");
        Assert.Empty(store.Queries.Get<ProcedureEffortQuery, object[]>(
            new ProcedureEffortQuery(current)).Require());
        Assert.Single(store.Memory.Reminders(current, "compile", 4096));
        object sample = Assert.Single(store.Queries.Get<ProcedureEffortQuery, object[]>(
            new ProcedureEffortQuery(current)).Require());
        Assert.Contains(procedure.Id, JsonSerializer.Serialize(sample));
        Assert.Empty(store.Queries.Get<ProcedureEffortQuery, object[]>(
            new ProcedureEffortQuery(current with { EventId = "other" })).Require());
    }

    private static ServiceProvider Runtime(ApplicationRuntime database) =>
        new ServiceCollection().AddSingleton(database).AddOruxApplication().BuildServiceProvider();
}
