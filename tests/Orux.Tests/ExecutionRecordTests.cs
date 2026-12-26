using Microsoft.Data.Sqlite;
using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Exercises persisted execution records and their evidence.</summary>
public sealed class ExecutionRecordTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory();
    /// <inheritdoc />
    public void Dispose() => directory.Delete(true);
    private SqliteDatabase Store(bool capture = true) => new(
        Path.Combine(directory.FullName, "records.db"),
        captureEvidence: capture);
    private static string Admit(SqliteDatabase store, string key = "key")
    {
        Run run = store.Runs.Admit("owner", new("echo", "orux-echo-v1", "hello", key, null, key));
        store.Runs.Next();
        return run.RunId;
    }

    /// <summary>Verifies that resuming updates the occurrence without recording success.</summary>
    [Fact]
    public void ResumeUpdatesOneOccurrenceWithoutClaimingSuccessfulSubstantiveExecution()
    {
        using SqliteDatabase store = Store();
        string run = Admit(store);
        store.Records.RecordActivity(run, "activity", "occurrence", "activity.started");
        store.Records.RecordActivity(run, "activity", "occurrence", "activity.waiting", 2);
        store.Records.RecordActivity(run, "activity", "occurrence", "activity.started");
        store.Records.RecordOperationalResult(
            run,
            "occurrence",
            UnsuccessfulCase.Failure,
            false,
            new(
            "original",
            "Safe",
            null,
            new(run, "origin")));
        store.Blocks.BlockEvent(
            run,
            "activity",
            "occurrence",
            "block.routed",
            new { exit = "operational" });
        store.Records.RecordActivity(
            run,
            "activity",
            "occurrence",
            "activity.operational_failure",
            3);
        ActivityOccurrence record = Assert.Single(store.Records.Occurrences("owner", run).Items);
        Assert.Equal("completed", record.Status);
        Assert.Equal("failure", record.ResultCase);
        Assert.Equal("propagated", record.Behavior);
        Assert.Equal(2, record.Activations);
        Assert.Equal(5, record.ObservedDurationMs);
        Assert.Equal(["operational"], record.Outcomes);
        Assert.NotNull(record.CompletedAt);
        Assert.Equal("origin", record.Provenance!.Origin!.Value.Evidence!.VisitId);
    }

    /// <summary>Verifies page limits and owner scoping for occurrences.</summary>
    [Fact]
    public void OccurrenceQueriesAreBoundedAndOwnerScoped()
    {
        using SqliteDatabase store = Store();
        string run = Admit(store);
        for (int i = 0;
i < 4;
i++)
            store.Records.RecordActivity(
                        run,
                        "activity",
                        "visit-" + i,
                        "activity.started");
        RecordPage<ActivityOccurrence> page = store.Records.Occurrences("owner", run, limit: 2);
        Assert.Equal(2, page.Items.Count);
        RecordPage<ActivityOccurrence> last =
            store.Records.Occurrences("owner", run, page.NextCursor, 2);
        Assert.Null(last.NextCursor);
        Assert.Equal(4, page.Items.Concat(last.Items).Select(x => x.Id).Distinct().Count());
        Assert.Throws<ApiError>(() => store.Records.Occurrences("stranger", run));
        Assert.Throws<ApiError>(() => store.Records.Occurrence("stranger", run, "visit-0"));
        Assert.Throws<ApiError>(() => store.Records.Occurrences("owner", run, "unrelated"));
        Assert.Throws<ApiError>(() => store.Records.Occurrences("owner", run, limit: 101));
    }

    /// <summary>Verifies that a dispatched operation remains unsettled until completion.</summary>
    [Fact]
    public void DispatchedOperationIsUnsettledUntilItsOutcomeIsKnown()
    {
        using SqliteDatabase store = Store(false);
        string run = Admit(store);
        string call = store.Tools.BeginLocalCall(run, "fixture");
        store.Tools.LocalIntent(run, call);
        ToolInvocationRecord active =
            Assert.Single(store.Records.ToolInvocations("owner", run).Items);
        Assert.True(active.Dispatched);
        Assert.False(active.Settled);
        Assert.False(active.Uncertain);
        store.Tools.EndLocalCall(run, call, false);
        ToolInvocationRecord uncertain =
            Assert.Single(store.Records.ToolInvocations("owner", run).Items);
        Assert.True(uncertain.Uncertain);
        Assert.Null(uncertain.SettledAt);
        Assert.False(uncertain.Settled);
    }

    /// <summary>Verifies that distinct evidence states remain distinguishable.</summary>
    [Fact]
    public void EvidenceDistinguishesNullMissingRedactionAndDisabledCapture()
    {
        using (SqliteDatabase store = Store())
        {
            string run = Admit(store);
            store.Records.RecordActivity(run, "activity", "occurrence", "activity.started");
            store.Blocks.VisitOutput("occurrence", "null");
            ValueEvidence value = store.Blocks.EvidenceValue(
                "owner",
                run,
                "occurrence",
                "output",
                "result");
            Assert.Equal("available", value.Availability);
            Assert.Equal(JsonValueKind.Null, value.Value!.Value.ValueKind);
            Assert.Equal(
                "unavailable",
                store.Blocks.EvidenceValue(
                    "owner",
                    run,
                    "occurrence",
                    "input",
                    "input").Availability);
            store.Catalog.Secrets.Register("private-key");
            store.Blocks.VisitInput("occurrence", "input", "\"private-key\"");
            Assert.Equal(
                "redacted",
                store.Blocks.EvidenceValue(
                    "owner",
                    run,
                    "occurrence",
                    "input",
                    "input").Availability);
        }
        using SqliteDatabase without = Store(false);
        string next = Admit(without, "other");
        without.Records.RecordActivity(next, "activity", "other", "activity.started");
        without.Blocks.VisitOutput("other", "false");
        Assert.Equal(
            "notCaptured",
            without.Blocks.EvidenceValue("owner", next, "other", "output", "result").Availability);
        Assert.Null(without.Blocks.EvidenceValue("owner", next, "other", "output", "result").Value);
        Assert.Throws<ApiError>(() => without.Blocks.ExpireEvidence("owner", next));
    }
    /// <summary>Tracks declaration and identity changes without capture of prompt text.</summary>
    [Fact]
    public void PrefixChangesIncludeRemovedToolsAndRevisedSchemas()
    {
        using SqliteDatabase store = Store(false);
        string run = Admit(store);
        void Record(params PromptPart[] parts)
        {
            string id = store.Accounting.Reserve(run, 20, 10, prompt: parts);
            Assert.True(store.Records.Settle(run, id, 10, 5));
        }

        var first = new PromptPart("system", "Review");
        var revised = new PromptPart("system", "Test");
        var tool = new PromptPart("tool definition", "read", JsonSerializer.SerializeToElement(1));
        Record(tool, first);
        Record(tool, revised);
        Record(tool with { Data = JsonSerializer.SerializeToElement(2) }, revised);
        Record(revised);
        IReadOnlyList<ModelInvocationRecord> rows =
            store.Records.ModelInvocations("owner", run).Items;
        Assert.Null(rows[0].PrefixComparison);
        Assert.Equal("identity", rows[1].PrefixComparison?.FirstChange);
        Assert.True(rows[1].PrefixComparison?.CommonBytes > 0);
        Assert.Equal("tools", rows[2].PrefixComparison?.FirstChange);
        Assert.Equal("tools", rows[3].PrefixComparison?.FirstChange);
        Assert.Equal(0L, rows[3].PrefixComparison?.CommonBytes);
    }

    /// <summary>Verifies model evidence size limits, redaction, and separate accounting.</summary>
    [Fact]
    public void ModelEvidenceIsBoundedRedactedAndIndependentOfAccounting()
    {
        using SqliteDatabase store = Store();
        string run = Admit(store);
        store.Catalog.Secrets.Register("secret-with-\"-quote");
        string attempt = store.Accounting.Reserve(
            run,
            20,
            10,
            prompt: [new("user", "secret-with-\"-quote")]);
        Assert.Equal(
            "redacted",
            store.Records.ModelEvidence("owner", run, attempt, "request").Availability);
        store.Accounting.RecordModelResponse(
            run,
            attempt,
            [new(
            "assistant",
            new string('x', 70000))]);
        ModelValueEvidence response =
            store.Records.ModelEvidence("owner", run, attempt, "response");
        Assert.Equal("truncated", response.Availability);
        Assert.Null(response.Value);
        Assert.Equal(1, store.Records.GetUsage("owner", run).Unsettled);
        Assert.Throws<ApiError>(
            () => store.Records.ModelEvidence("other", run, attempt, "response"));
        Assert.True(store.Records.Settle(run, attempt, 10, 5));
        store.Runs.Observe(
            store.Runs.Get("owner", run),
            "completed",
            JsonSerializer.SerializeToElement("done"));
        store.Blocks.ExpireEvidence("owner", run);
        Assert.Equal(
            "expired",
            store.Records.ModelEvidence("owner", run, attempt, "request").Availability);
        Assert.Equal(10, store.Records.GetUsage("owner", run).ReportedInput);
        Assert.Equal(
            "settled",
            Assert.Single(store.Records.ModelInvocations("owner", run).Items).Status);
    }

    /// <summary>Verifies record change scoping and persistence.</summary>
    [Fact]
    public void RecordChangesAreOwnerScopedAndSurviveReopening()
    {
        string run;
        long revision;
        using (SqliteDatabase store = Store())
        {
            run = Admit(store);
            revision = store.Records.RecordChange("owner", run).Revision;
            store.Records.RecordActivity(run, "activity", "occurrence", "activity.started");
            Assert.Equal(revision + 1, store.Records.RecordChange("owner", run).Revision);
            Assert.Throws<ApiError>(() => store.Records.RecordChange("other", run));
        }
        using SqliteDatabase reopened = Store();
        Assert.True(reopened.Records.RecordChange("owner", run).Revision >= revision + 1);
        Assert.Single(reopened.Records.Occurrences("owner", run).Items);
    }

    /// <summary>Verifies that escaped secrets are redacted before evidence is stored.</summary>
    [Fact]
    public void ActivityEvidenceRedactsEscapedSecretsBeforeStorage()
    {
        using SqliteDatabase store = Store();
        string run = Admit(store);
        store.Records.RecordActivity(run, "activity", "occurrence", "activity.started");
        store.Catalog.Secrets.Register("quote-\"-secret");
        store.Blocks.VisitOutput(
            "occurrence",
            JsonSerializer.Serialize(
            new { content = "quote-\"-secret", valid = false }));
        ValueEvidence evidence = store.Blocks.EvidenceValue(
            "owner",
            run,
            "occurrence",
            "output",
            "result");
        Assert.Equal("redacted", evidence.Availability);
        Assert.Equal("[redacted]", evidence.Value!.Value.GetProperty("content").GetString());
        Assert.False(evidence.Value.Value.GetProperty("valid").GetBoolean());
    }

    /// <summary>Verifies that the model attempt is linked even without prompt evidence.</summary>
    [Fact]
    public void ToolAdmissionCapturesItsOwningModelAttemptWithoutPromptEvidence()
    {
        using SqliteDatabase store = Store(false);
        string run = Admit(store);
        store.Records.RecordActivity(run, "agent", "owner-occurrence", "activity.started");
        store.Catalog.CurrentBlock.Value = (run, "agent", "owner-occurrence");
        try
        {
            string attempt = store.Accounting.Reserve(run, 20, 10);
            store.Records.Settle(run, attempt, 10, 5);
            string call = store.Tools.BeginLocalCall(run, "fixture");
            store.Tools.EndLocalCall(run, call, true);
            ToolInvocationRecord record =
                Assert.Single(store.Records.ToolInvocations("owner", run).Items);
            Assert.Equal(attempt, record.ModelInvocationId);
            Assert.Equal("owner-occurrence", record.OccurrenceId);
            Assert.Equal(
                "notCaptured",
                store.Records.ToolEvidence("owner", run, call).Availability);
            Assert.Equal(
                "notCaptured",
                store.Records.ModelEvidence("owner", run, attempt, "request").Availability);
        }
        finally
        {
            store.Catalog.CurrentBlock.Value = null;
        }
    }


    private SqliteConnection OpenRecords()
    {
        string path = Path.Combine(directory.FullName, "records.db");
        var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        return connection;
    }

    private static long PayloadCount(SqliteConnection db)
    {
        using SqliteCommand command = db.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM evidence_payloads";
        return (long)command.ExecuteScalar()!;
    }

    /// <summary>Only the last reference releases a body. Expiry stays within one run.</summary>
    [Fact]
    public void LargeEvidenceSurvivesReplacementRestartAndIndependentExpiry()
    {
        string text = new('x', 4096);
        string body = JsonSerializer.Serialize(text);
        string first;
        string second;
        using (SqliteDatabase store = Store())
        {
            first = Admit(store);
            store.Records.RecordActivity(first, "activity", "one", "activity.started");
            store.Records.RecordActivity(first, "activity", "two", "activity.started");
            store.Blocks.VisitInput("one", "input", body);
            store.Blocks.VisitOutput("two", body);
            using SqliteConnection db = OpenRecords();
            Assert.Equal(1, PayloadCount(db));
            store.Blocks.VisitInput("one", "input", "1");
            Assert.Equal(1, PayloadCount(db));
            store.Blocks.VisitOutput("two", "2");
            Assert.Equal(0, PayloadCount(db));
            store.Blocks.VisitOutput("two", body);
            store.Runs.Observe(
                store.Runs.Get("owner", first),
                "completed",
                JsonSerializer.SerializeToElement(2));
            second = Admit(store, "second");
            store.Records.RecordActivity(second, "activity", "other", "activity.started");
            store.Blocks.VisitOutput("other", body);
            Assert.Equal(2, PayloadCount(db));
        }
        using SqliteDatabase reopened = Store();
        using SqliteConnection check = OpenRecords();
        reopened.Blocks.ExpireEvidence("owner", first);
        Assert.Equal(1, PayloadCount(check));
        ValueEvidence expired =
            reopened.Blocks.EvidenceValue("owner", first, "two", "output", "result");
        Assert.Equal("expired", expired.Availability);
        Assert.Null(expired.Value);
        ValueEvidence live =
            reopened.Blocks.EvidenceValue("owner", second, "other", "output", "result");
        Assert.Equal(text, live.Value!.Value.GetString());
        Assert.Throws<ApiError>(
            () => reopened.Blocks.EvidenceValue("owner", first, "other", "output", "result"));
    }

    /// <summary>Redaction and capture limits apply before sharing a payload.</summary>
    [Fact]
    public void PayloadSharingUsesCapturedBytesOnly()
    {
        using SqliteDatabase store = Store();
        using SqliteConnection db = OpenRecords();
        string run = Admit(store);
        store.Records.RecordActivity(run, "activity", "visit", "activity.started");
        store.Blocks.VisitOutput("visit", JsonSerializer.Serialize(new string('x', 1021)));
        Assert.Equal(0, PayloadCount(db));
        store.Blocks.VisitOutput("visit", JsonSerializer.Serialize(new string('x', 1022)));
        Assert.Equal(1, PayloadCount(db));
        store.Blocks.VisitOutput("visit", JsonSerializer.Serialize(new string('x', 70000)));
        Assert.Equal(0, PayloadCount(db));
        store.Catalog.Secrets.Register("private-key");
        string json = JsonSerializer.Serialize(new string('x', 4096) + "private-key");
        store.Blocks.VisitOutput("visit", json);
        ValueEvidence value = store.Blocks.EvidenceValue("owner", run, "visit", "output", "result");
        Assert.Equal("redacted", value.Availability);
        Assert.DoesNotContain("private-key", value.Value!.Value.GetRawText());
        using SqliteCommand command = db.CreateCommand();
        command.CommandText = "SELECT body FROM evidence_payloads";
        Assert.Equal(value.Value.Value.GetRawText(), command.ExecuteScalar());
    }

    /// <summary>Version 11 inline evidence remains readable through the upgrade.</summary>
    [Fact]
    public void InlineEvidenceSurvivesUpgrade()
    {
        string run;
        using (SqliteDatabase store = Store())
        {
            run = Admit(store);
            store.Records.RecordActivity(run, "activity", "legacy", "activity.started");
            store.Blocks.VisitOutput("legacy", "42");
        }
        using (SqliteConnection db = OpenRecords())
        {
            using SqliteCommand command = db.CreateCommand();
            command.CommandText = """
                DROP TRIGGER evidence_removed;
                DROP TRIGGER evidence_replaced;
                DROP INDEX evidence_references;
                ALTER TABLE occurrence_evidence DROP COLUMN payload_id;
                DROP TABLE evidence_payloads;
                PRAGMA user_version=11;
                """;
            command.ExecuteNonQuery();
        }
        using SqliteDatabase upgraded = Store();
        ValueEvidence value =
            upgraded.Blocks.EvidenceValue("owner", run, "legacy", "output", "result");
        Assert.Equal(42, value.Value!.Value.GetInt32());
        upgraded.Blocks.VisitOutput("legacy", JsonSerializer.Serialize(new string('x', 2048)));
        using SqliteConnection check = OpenRecords();
        Assert.Equal(1, PayloadCount(check));
    }
}
