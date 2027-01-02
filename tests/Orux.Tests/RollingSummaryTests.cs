using Microsoft.Data.Sqlite;
using Orux.Domain;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Checks the storage and visibility of successive compactions.</summary>
public sealed class RollingSummaryTests
{
    /// <summary>Only new exchanges and the preceding summary become direct sources.</summary>
    [Fact]
    public void SummaryChain()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var db = new SqliteWriteContext(connection);
        new SchemaInitialization(db).Initialize(0);
        var graph = new GraphStore(db);
        var writer = new GraphWriter(
            graph,
            new SqliteDiscoveryStore(db),
            new SqliteConversationStore(db),
            new Catalog());

        GraphMemory? previous = null;
        foreach (long seq in new long[] { 1, 3, 5 })
        {
            string id = GraphMemory.Address(seq);
            db.Execute(
                """
                INSERT INTO runs(id,owner,key,fingerprint,workflow,version,prompt,state,
                    created,updated) VALUES(@id,'local',@id,@id,@id,@id,@id,'done','now','now');
                INSERT INTO brain_inbox(event,thread,message,remember,created,state,run,reply)
                VALUES(@id,'thread','question',0,'now','handled',@id,'answer');
                INSERT INTO dialogue_turns(seq,event,thread) VALUES(@seq,@id,'thread');
                """,
                new { seq, id });
            writer.Capture(seq, id, false);
            GraphMemory summary = writer.Summarise("continuity", previous, [seq]);
            graph.AddSummary("thread", summary.Id);
            Assert.Equal(seq, Assert.Single(summary.Sources));
            Assert.Equal(
                $"[{seq}]",
                db.Scalar<string>(
                    "SELECT json_extract(data,'$.Sources') FROM graph_versions WHERE id=@Id",
                    new { summary.Id }));
            string[] expected = previous == null ? [id] : [id, previous.Id];
            Assert.Equal(expected, graph.Neighbours(summary.Id, 5).Select(edge => edge.Target));
            previous = graph.LatestSummary("thread");
        }

        Assert.Equal(new long[] { 1, 3, 5 }, previous!.Sources.Order());
        Assert.Equal(3, graph.Search("continuity", 5, 4).Count);
        db.Execute("INSERT INTO dialogue_exclusions VALUES('m3')");
        Assert.Equal("m2", graph.LatestSummary("thread")?.Id);
        Assert.Null(graph.Find("m6", 5));
        Assert.Equal("m2", Assert.Single(graph.Search("continuity", 5, 4)).Id);
        Assert.DoesNotContain(graph.Neighbours("m5", 5), edge => edge.Source == "m6");
    }
}
