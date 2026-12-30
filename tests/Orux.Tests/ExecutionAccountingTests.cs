using Orux.Application;
using Microsoft.Data.Sqlite;
using System.Text.Json;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Verifies durable execution accounting and admission limits.</summary>
public sealed class ExecutionAccountingTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory();
    private string Path => System.IO.Path.Combine(directory.FullName, "records.db");
    /// <inheritdoc />
    public void Dispose() => directory.Delete(true);
    private static string Admit(ApplicationRuntime store)
    {
        Run run =
            store.Admit("owner", new("echo", "orux-echo-v1", "hello", "key", null, "key"));
        store.Dispatch.Next();
        return run.RunId;
    }
    /// <summary>A failed evidence write rolls back the attempt and its prompt history.</summary>
    [Fact]
    public void FailedEvidenceCannotBecomeThePreviousPrompt()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        string run = Admit(store);
        string Reserve() => store.Accounting.Reserve(run, 20, 10, prompt: [new("user", "hello")]);
        string first = Reserve();
        store.Accounting.Settle(run, first, 10, 6);
        using var db = new SqliteConnection($"Data Source={Path};Pooling=False");
        db.Open();
        using SqliteCommand command = db.CreateCommand();
        command.CommandText = """
            CREATE TRIGGER fail_comparison BEFORE UPDATE OF previous ON attempts
            BEGIN SELECT RAISE(ABORT, 'comparison_failed'); END;
            """;
        command.ExecuteNonQuery();
        Assert.Throws<SqliteException>(() => Reserve());
        command.CommandText = "DROP TRIGGER fail_comparison";
        command.ExecuteNonQuery();
        string retry = Reserve();
        command.CommandText = "SELECT count(*) FROM attempts";
        Assert.Equal(2L, command.ExecuteScalar());
        command.CommandText = "SELECT previous FROM attempts WHERE id=$retry";
        command.Parameters.AddWithValue("$retry", retry);
        Assert.Equal(first, command.ExecuteScalar());
    }

    /// <summary>Checks retained tool identity after prompt reduction.</summary>
    [Fact]
    public void IdenticalSearchesRequireIndependentDelivery()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        string run = Admit(store);
        string child = store.Admit(
            "owner",
            new("echo", "orux-echo-v1", "other", "next", null, "next")).RunId;
        using var db = new SqliteConnection($"Data Source={Path};Pooling=False");
        db.Open();
        using SqliteCommand command = db.CreateCommand();
        command.CommandText = """
            INSERT INTO recall_receipts(root,run,visit,digest,sources)
            VALUES($root,$root,'first',$digest,'[]'),($root,$other,'second',$digest,'[]')
            """;
        command.Parameters.AddWithValue("$root", run);
        command.Parameters.AddWithValue("$other", child);
        command.Parameters.AddWithValue("$digest", RecallTracking.RecallDigest("{}"));
        command.ExecuteNonQuery();
        JsonElement retained = JsonSerializer.SerializeToElement(
            new { InvocationRun = child, Result = new { value = "{}" } });
        string attempt = store.Accounting.Reserve(
            run,
            20,
            10,
            prompt: [new("tool", "Tool result", retained)]);
        store.Accounting.Settle(run, attempt, 10, 6);
        command.CommandText = "SELECT count(*) FROM recall_deliveries";
        Assert.Equal(1L, command.ExecuteScalar());
        command.CommandText = """
            SELECT visit FROM recall_deliveries JOIN recall_receipts ON receipt=id
            """;
        Assert.Equal("second", command.ExecuteScalar());
        store.Accounting.Reserve(run, 20, 10, prompt: [new("user", "{}")]);
        command.CommandText = "SELECT count(*) FROM recall_deliveries";
        Assert.Equal(1L, command.ExecuteScalar());
        command.CommandText = "SELECT count(*) FROM recall_ambiguities";
        Assert.Equal(2L, command.ExecuteScalar());
    }

    private void DeleteEvidence()
    {
        using var db = new SqliteConnection($"Data Source={Path};Pooling=False");
        db.Open();
        using SqliteCommand command = db.CreateCommand();
        command.CommandText = "DELETE FROM occurrence_evidence; DELETE FROM model_evidence;";
        command.ExecuteNonQuery();
    }

    /// <summary>Verifies activity charges after evidence removal and resumption.</summary>
    [Fact]
    public void ActivityChargesSurviveEvidenceDeletionAndChargeResumptions()
    {
        using ApplicationRuntime store =
            SqliteDatabase.Open(Path, new ExecutionLimits(Activities: 2));
        string run = Admit(store);
        store.Records.RecordActivity(run, "activity", "same-occurrence", "activity.started");
        DeleteEvidence();
        store.Records.RecordActivity(run, "activity", "same-occurrence", "activity.started");
        DeleteEvidence();
        Assert.Equal(
            "activity_limit",
            Assert.Throws<InvalidOperationException>(
            () =>
            store.Records.RecordActivity(
                run,
                "activity",
                "another-occurrence",
                "activity.started")).Message);
    }

    /// <summary>Verifies that failed concurrent admissions consume the tool budget.</summary>
    [Fact]
    public async Task ConcurrentFailedToolAdmissionsConsumeBudgetWithoutJournal()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path, new ExecutionLimits(Tools: 3));
        string run = Admit(store);
        int admitted = 0;
        await Task.WhenAll(
            Enumerable.Range(0, 12).Select(
            _ => Task.Run(
            () =>
        {
            try
            {
                string call = store.Tools.BeginLocalCall(run, "fixture");
                Interlocked.Increment(ref admitted);
                store.Tools.EndLocalCall(run, call, false);
            }
            catch (InvalidOperationException e) when (e.Message == "tool_limit")
            {
            }
        })));
        Assert.Equal(3, admitted);
        DeleteEvidence();
        Assert.Equal(
            "tool_limit",
            Assert.Throws<InvalidOperationException>(
            () => store.Tools.BeginLocalCall(
            run)).Message);
    }

    /// <summary>Verifies that a session mutation receipt survives restart independently.</summary>
    [Fact]
    public void SessionMutationReceiptDoesNotNeedVisitOrEvidenceAndSurvivesRestart()
    {
        string run;
        var variable = new WorkflowVariable(
            "count",
            "session",
            JsonSerializer.SerializeToElement(
            new { type = "integer" }));
        using (ApplicationRuntime store = SqliteDatabase.Open(Path))
        {
            run = Admit(store);
            store.Blocks.PutBlockValue(run, variable.Key, "0");
            Assert.Equal(
                "1",
                store.Blocks.AssignTypedVariable(
                run,
                "occurrence",
                variable,
                JsonSerializer.SerializeToElement(
                1),
                true));
            DeleteEvidence();
        }
        using ApplicationRuntime recovered = SqliteDatabase.Open(Path);
        Assert.Equal(
            "1",
            recovered.Blocks.AssignTypedVariable(
            run,
            "occurrence",
            variable,
            JsonSerializer.SerializeToElement(
            1),
            true));
        Assert.Equal("1", recovered.Blocks.BlockValue(run, variable.Key));
    }

    /// <summary>Verifies that service tool receipts survive evidence removal.</summary>
    [Fact]
    public void ServiceToolReceiptSurvivesEvidenceRemoval()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path, new ExecutionLimits(Tools: 1));
        string run = Admit(store);
        Assert.Equal("orux", store.Tools.ServiceName(run));
        DeleteEvidence();
        Assert.False(store.Tools.LocalUncertain(run));
        Assert.Equal(
            "tool_limit",
            Assert.Throws<InvalidOperationException>(
            () => store.Tools.BeginLocalCall(
            run)).Message);
    }

    /// <summary>Verifies model attempt correlation without prompt evidence.</summary>
    [Fact]
    public void ConcurrentModelCorrelationDoesNotRequirePrompts()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        string run = Admit(store);
        using var first = new OperationScope(run, "first", CancellationToken.None);
        store.Catalog.CurrentBlock.Value = (run, "agent-a", "first");
        string attempt = store.Accounting.Reserve(run, 10, 10);
        DeleteEvidence();
        using var second = new OperationScope(run, "second", CancellationToken.None);
        store.Catalog.CurrentBlock.Value = (run, "agent-b", "second");
        string other = store.Accounting.Reserve(run, 10, 10);
        Assert.True(store.Dispatch.OperationUncertain(run, "first"));
        Assert.False(store.Dispatch.OperationUncertain(run, "unrelated"));
        Assert.True(store.Records.Settle(run, attempt, 1, 1));
        Assert.True(store.Records.Settle(run, other, 1, 1));
    }
}
