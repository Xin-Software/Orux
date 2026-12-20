using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // A comparison is an explicit investigation. It can cross retirement boundaries,
    // but only retained operator episodes and personal discoveries are eligible.
    internal object? RelatedExperiences(BrainReceipt item, JsonObject request)
    {
        if (request["compare"] is not { } token
            || !(IsOperatorEvent(item.EventId) || IsDiscovery(item.EventId)))
            return null;
        string topic = token.GetValue<string>().Trim();
        if (topic.Length is 0 or > 128)
            throw new ApiError(422, "invalid_comparison");
        lock (writer.Sync)
        {
            int limit = Math.Min(8, Activation(item.RunId!).Settings.RecallLimit);
            if (limit == 0)
                return null;
            List<string> matches = MatchDocuments(new("local", true), topic, out _);
            IEnumerable<StoredDocument> candidates = matches
                .Distinct().Select(id => ReadDocument("local", id))
                .Where(d => d.EvidenceEvents != null);
            StoredDocument[] documents = FitEvidence(candidates, limit, 8192);
            RecordLearningReads(item, documents);
            string[] events = documents.SelectMany(d => d.EvidenceEvents!)
                .Distinct().Take(64).ToArray();
            return new { topic, documents, experiences = RelatedEpisodes(topic, events, limit) };
        }
    }

    private List<object> RelatedEpisodes(string topic, string[] events, int limit) =>
        writer.Rows<object>(
            """
            WITH recent AS (
                SELECT event FROM focus_episodes ORDER BY rowid DESC LIMIT 128
            ), matches AS (
                SELECT e.event,e.focus,b.run,b.message,b.reply,e.seq
                FROM focus_episodes e JOIN brain_inbox b USING(event)
                WHERE b.state='handled' AND instr(b.event,' ')=0 AND
                    (e.event IN (SELECT value FROM json_each($0)) OR
                     (e.event IN recent AND instr(lower(b.message),lower($1))>0))
            )
            SELECT event,focus,run,substr(message,1,384),substr(reply,1,256),
                length(message)>384 OR length(reply)>256 FROM matches
            ORDER BY seq DESC LIMIT $2
            """,
            row => new
            {
                eventId = row.GetString(0),
                contextId = row.GetString(1),
                runId = row.GetString(2),
                message = row.GetString(3),
                reply = row.GetString(4),
                truncated = row.GetBoolean(5),
            },
            JsonSerializer.Serialize(events),
            topic,
            limit
        );

    private string[] DiscoverySources(
        Discovery change,
        string[] events,
        bool requireCurrent = true
    )
    {
        if (change.Sources is not { } selection)
            return events;
        if (selection.Length is 0 or > 32 || (requireCurrent && !selection.Intersect(events).Any()))
            throw new ApiError(422, "invalid_evidence");
        string[] prior = selection.Except(events).ToArray();
        if (writer.Scalar(
            """
            SELECT count(*) FROM focus_episodes JOIN brain_inbox USING(event)
            WHERE state='handled' AND instr(event,' ')=0
                AND event IN (SELECT value FROM json_each($0))
            """,
            JsonSerializer.Serialize(prior)
        ) is not long count || count != prior.Length)
            throw new ApiError(422, "invalid_evidence");
        return selection.Distinct().ToArray();
    }
}
