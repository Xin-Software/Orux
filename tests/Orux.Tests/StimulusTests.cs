using Orux.Application;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.AI;
using Orux.AI;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Tests durable scheduling and learning without inference.</summary>
public sealed class StimulusTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory();
    private string Path => System.IO.Path.Combine(root.FullName, "brain.db");

    /// <inheritdoc/>
    public void Dispose() => root.Delete(true);

    private object? Query(string sql, string value = "")
    {
        using var db = new SqliteConnection($"Data Source={Path};Pooling=False");
        db.Open();
        using SqliteCommand command = db.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$value", value);
        return command.ExecuteScalar();
    }

    private BrainReceipt Start(string id)
    {
        Query(
            """
            INSERT OR IGNORE INTO discovery_config(singleton,revision,paused,hourly)
            VALUES(1,'{}',1,24);
            INSERT INTO brain_inbox(event,thread,message,remember,created,state)
            VALUES($value,'work','build',1,datetime('now'),'running');
            """,
            id);
        return new(id, "work", "build", "running", null, null, null, []);
    }

    private void Assess(ApplicationRuntime store, string id, string key, string priority = "normal")
    {
        store.Discovery.RequestInterest(
            Start(id),
            new()
            {
                ["topic"] = key,
                ["opportunity"] = key,
                ["motivation"] = "reduce effort",
                ["priority"] = priority,
            });
    }

    /// <summary>Only the scheduler owns a hold, including after a restart.</summary>
    [Fact]
    public void CheckpointCannotHoldAnAdmittedStimulus()
    {
        using (ApplicationRuntime initial = SqliteDatabase.Open(Path))
        {
            Start("task");
            Query(
                """
                UPDATE brain_inbox SET state='queued',attempts=1,reason=$value;
                """,
                BudgetPolicy.HeldReason);
        }
        using ApplicationRuntime reopened = SqliteDatabase.Open(Path);
        Assert.Equal("task", Query(SqliteBrainStore.NextQueuedEvent));
        Assert.Equal(BudgetPolicy.HeldReason, Query("SELECT reason FROM brain_inbox"));
        Query("UPDATE brain_inbox SET operating_held=1,reason='continue'");
        Assert.Null(Query(SqliteBrainStore.NextQueuedEvent));
    }

    /// <summary>Unsuccessful foreground work cannot launch background research.</summary>
    [Theory]
    [InlineData("ignored")]
    [InlineData("failed")]
    [InlineData("uncertain")]
    public void RejectInterest(string state)
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        Assess(store, "a", "release");
        Assert.Equal("staged", Query("SELECT state FROM discovery_items"));
        Query("UPDATE brain_inbox SET state=$value", state);
        Assert.Equal("discarded", Query("SELECT state FROM discovery_items"));
        Assert.Equal(0L, Query("SELECT count(interest) FROM discovery_items"));
    }

    /// <summary>A withdrawn follow-up leaves active work and independent evidence intact.</summary>
    [Fact]
    public void BackgroundReassessment()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        Assess(store, "a", "release");
        Assess(store, "b", "test");
        Query("UPDATE brain_inbox SET state='handled'");
        string run =
            store.Admit("local", new("echo", "orux-echo-v1", "hi", "k", null, "k")).RunId;
        Query(
            """
            UPDATE discovery_items SET state='running',attempts=1,run=$value WHERE origin='b'
            """,
            run);
        string parent = (string)Query("SELECT id FROM discovery_items WHERE origin='b'")!;
        store.Discovery.RequestInterest(
            new(" discovery b", "work", parent, "running", run, null, null, []),
            new()
            {
                ["topic"] = "release timing",
                ["opportunity"] = "release",
                ["motivation"] = "no further benefit",
                ["priority"] = "dormant",
            });
        Assert.Equal("pending", Query("SELECT state FROM discovery_items WHERE origin='a'"));
        Query("UPDATE discovery_items SET state='done' WHERE state='staged'");
        Assert.Equal("done", Query("SELECT state FROM discovery_items WHERE origin='a'"));
        Assert.Equal("running", Query("SELECT state FROM discovery_items WHERE id=$value", parent));
    }

    /// <summary>A late checkpoint cannot revive a more recently withdrawn opportunity.</summary>
    [Fact]
    public void ReassessAfterDeferral()
    {
        using (ApplicationRuntime store = SqliteDatabase.Open(Path))
        {
            Assess(store, "a", "build");
            Query("UPDATE brain_inbox SET state='deferred'");
            Assess(store, "b", "build", "dormant");
            Query("UPDATE brain_inbox SET state='handled' WHERE event='b'");
        }
        using ApplicationRuntime resumed = SqliteDatabase.Open(Path);
        Query("UPDATE brain_inbox SET state='handled' WHERE event='a'");
        Assert.Equal(0L, Query("SELECT count(*) FROM discovery_items WHERE state!='done'"));
        for (int i = 0;
i < 5;
i++)
        {
            Assess(resumed, $"work{i}", $"other{i}");
            Query("UPDATE brain_inbox SET state='handled' WHERE state='running'");
        }
        JsonElement groups =
            JsonSerializer.SerializeToElement(
                resumed.Queries.Get<FindAssessmentsQuery, List<Assessment>>(
                new FindAssessmentsQuery("Build")).Require());
        JsonElement group = Assert.Single(groups.EnumerateArray());
        Assert.Equal(2, group.GetProperty("origins").GetInt32());
        Assert.Equal("dormant", group.GetProperty("priority").GetString());
    }

    /// <summary>Closing the active lease preserves usage and the original event.</summary>
    [Fact]
    public void YieldAfterLease()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(
            Path,
            new ExecutionLimits
            {
                Weekly = new(Models: [new("local", "model", 100, 20)], OperatingTokens: 1),
            });
        BrainReceipt task = Start("task");
        string run =
            store.Admit("local", new("echo", "orux-echo-v1", "hi", "k", null, "k")).RunId;
        Query(
            """
            INSERT INTO brain_origins(run,event) VALUES($value,'task');
            INSERT INTO operating_admissions(root,stimulus,period) VALUES($value,'event:task',0);
            """,
            run);
        store.Allowance.CheckOperatingLease(run);
        Assert.Equal(1L, Query("SELECT count(*) FROM active_admissions"));
        Query("UPDATE runs SET updated=datetime(created,'+2 hours') WHERE id=$value", run);
        store.Allowance.CheckOperatingLease(run);
        Assert.Equal(0L, Query("SELECT count(*) FROM active_admissions"));
        Assert.Equal(1L, Query("SELECT count(*) FROM operating_admissions"));
        object progress = store.Queries.Get<ObjectiveProgressQuery, object>(
            new ObjectiveProgressQuery(task with { RunId = run })).Require();
        JsonElement view = JsonSerializer.SerializeToElement(progress);
        Assert.Equal(1, view.GetProperty("cumulative").GetProperty("activations").GetInt32());
    }

    /// <summary>Older cues exclude the resumed subject and leave all subjects intact.</summary>
    [Fact]
    public void ShowOlderSubjects()
    {
        using ApplicationRuntime store = SqliteDatabase.Open(Path);
        Query(
            """
            WITH RECURSIVE turns(n) AS (VALUES(1) UNION ALL SELECT n+1 FROM turns WHERE n<15)
            INSERT INTO working_memory
            SELECT 's'||n,'project',1,'detailed',2,datetime('now'),n,'' FROM turns;
            """);
        JsonElement view = JsonSerializer.SerializeToElement(
            store.Queries.Get<AttentionCuesQuery, object>(new AttentionCuesQuery("s1")).Require());
        Assert.Equal("s1", view.GetProperty("contexts")[0].GetProperty("id").GetString());
        Assert.Equal("s2", view.GetProperty("older")[0].GetProperty("id").GetString());
        Assert.Equal(15L, store.Queries.Get<SubjectCountQuery, long>(
            new SubjectCountQuery()).Require());
    }

    /// <summary>Removes older turns before current tool batches.</summary>
    [Fact]
    public void CompactMixedHistory()
    {
        ChatMessage[] messages =
        [
            new(ChatRole.System, "policy"),
            new(ChatRole.User, "previous"),
            new(ChatRole.Assistant, "old answer"),
            new(ChatRole.User, "current"),
            new(ChatRole.Assistant, [new FunctionCallContent("1", "search")]),
            new(ChatRole.Tool, [new FunctionResultContent("1", "a")]),
            new(ChatRole.Assistant, [new FunctionCallContent("2", "search")]),
            new(ChatRole.Tool, [new FunctionResultContent("2", "b")]),
        ];
        Range[] ranges = RequestCost.Removable(messages, true).ToArray();
        Assert.Equal(new Range[] { 1..3, 4..6 }, ranges);
        Assert.Equal(
            new[] { messages[0], messages[3], messages[6], messages[7] },
            RequestCost.Omit(messages, ranges));
    }
}
