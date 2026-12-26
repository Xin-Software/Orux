using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed class BeliefCommands(
    SqliteWriteContext writer,
    Catalog Catalog,
    RunCommands Runs)
{
    private const string LearningPrefix = " consolidate ";

    internal static bool IsLearning(string id) =>
        id.StartsWith(LearningPrefix, StringComparison.Ordinal);

    internal void InitializeLearning() => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS brain_beliefs(
            event TEXT PRIMARY KEY REFERENCES brain_inbox(event),topic TEXT NOT NULL,
            events TEXT NOT NULL,decision TEXT
        );
        CREATE INDEX IF NOT EXISTS belief_topic ON brain_beliefs(topic);
        UPDATE brain_beliefs SET topic=lower(topic) WHERE topic!=lower(topic);
        UPDATE brain_beliefs SET decision='superseded'
        WHERE decision='approved' AND rowid NOT IN (
            SELECT max(rowid) FROM brain_beliefs WHERE decision='approved' GROUP BY topic
        );
        """);

    private static string[] EvidenceIds(JsonElement data, string key)
    {
        if (!data.TryGetProperty(key, out JsonElement items)
            || items.ValueKind != JsonValueKind.Array || items.GetArrayLength() > 8)
            throw new ApiError(422, "invalid_evidence");
        string[] ids = items.EnumerateArray().Select(
            item =>
                 Fields.Key(item.ValueKind == JsonValueKind.String ? item.GetString()
                     : null)).ToArray();
        if (ids.Distinct().Count() != ids.Length)
            throw new ApiError(422, "invalid_evidence");
        return ids;
    }

    internal object Consolidate(string topic, JsonElement data)
    {
        Catalog.Secrets.Reject(topic);
        string[] ids = EvidenceIds(data, "events");
        if (ids.Length < 2)
            throw new ApiError(422, "invalid_evidence");
        string events = JsonSerializer.Serialize(ids);
        return writer.Write(
            () =>
            {
                if (!writer.Brain.RequireBrain().Enabled)
                    throw new ApiError(409, "brain_disabled");
                if (writer.Conversation.FocusEpisodes.ReadConsolidate(events)
                    is not long count || count != ids.Length)
                    throw new ApiError(422, "invalid_evidence");
                RequireNewEvidence(topic, events);
                string id = LearningPrefix + Guid.NewGuid().ToString("N");
                writer.Brain.BrainInbox.InsertConsolidate(id, topic, Now());
                writer.Conversation.BrainBeliefs.InsertConsolidate(id, topic, events);
                writer.AfterCommit(Runs.Wake);
                return Beliefs(topic, 0)[0];
            });
    }

    private void RequireNewEvidence(string topic, string events)
    {
        if (writer.Conversation.BrainBeliefs.ReadRequireNewEvidenceTopic(topic) != null)
            throw new ApiError(409, "belief_pending");
        if (writer.Conversation.BrainBeliefs.ReadRequireNewEvidence(events, topic) == null)
            throw new ApiError(409, "no_new_evidence");
    }

    internal object ReviewBelief(string topic, string id, string decision) => writer.Write(
        () =>
        {
            if (decision is not ("approve" or "reject"))
                throw new ApiError(422, "invalid_decision");
            if (decision == "approve")
                writer.Conversation.BrainBeliefs.UpdateReviewBeliefDecision(topic);
            if (writer.Conversation.BrainBeliefs.UpdateReviewBelief(
                    decision == "approve" ? "approved" : "rejected",
                    topic,
                    LearningPrefix + id) != 1)
                throw new ApiError(409, "belief_changed");
            return Beliefs(topic, 0)[0];
        });

    internal sealed record Belief(string Topic, string Run, string Text, string Id);

    internal Belief[] RecallBeliefs(string text, int limit) =>
        limit <= 0 ? [] : writer.Conversation.BrainBeliefs.RecallBeliefs(text, limit)
            .Select(row => new Belief(
                row.Topic,
                row.Run,
                row.Reply,
                row.Event[LearningPrefix.Length..])).ToList().ToArray();

    internal object[] Experiences(string id) =>
        !IsLearning(id) ? [] : writer.Conversation.FocusEpisodes.Experiences(id)
        .Select(row => (object)new
        {
            @event = row.Event,
            context = row.Focus,
            run = row.Run,
            time = row.Created,
            excerpt = row.Excerpt,
            prediction = row.Prediction,
            evaluation = row.Evaluation,
            observation = row.Observation,
            confidence = row.Confidence,
            desiredOutcome = row.DesiredOutcome,
            expectations = RelatedPredictions(row.Event),
        }).ToList().ToArray();

    // Keep each episode distinct even when it gave rise to several predictions.
    private object RelatedPredictions(string eventId) =>
        writer.Promise.BrainPromises.RelatedPredictions(eventId).Select(row => new
        {
            id = row.Id,
            prediction = row.Prediction,
            confidence = row.Confidence,
            evaluation = row.Evaluation,
            observation = row.Observation,
            desiredOutcome = row.DesiredOutcome,
        }).ToList();

    internal string CheckCandidate(string id, string reply)
    {
        JsonElement result;
        try
        {
            result = JsonSerializer.Deserialize<JsonElement>(reply);
        }
        catch (JsonException)
        {
            throw new ApiError(422, "invalid_belief");
        }
        Fields.Object(result, "belief", "opposed");
        string? belief = Fields.Text(result, "belief", 512);
        if (string.IsNullOrWhiteSpace(belief) || belief.Contains('\0'))
            throw new ApiError(422, "invalid_belief");
        Catalog.Secrets.Reject(belief);
        string[] opposed = EvidenceIds(result, "opposed");
        lock (writer.Sync)
            if (opposed.Except(ExperienceIds(id)).Any())
                throw new ApiError(422, "invalid_evidence");
        return JsonSerializer.Serialize(new { belief, opposed });
    }

    internal bool SaveCandidate(string id, string reply)
    {
        return writer.Write(
            () =>
            {
                writer.Brain.BrainInbox.UpdateSaveCandidate(id, CheckCandidate(id, reply));
                return true;
            });
    }

    private IEnumerable<string> ExperienceIds(string id) =>
        writer.Conversation.BrainBeliefs.ExperienceIds(id);

    internal object[] Beliefs(string topic, long offset)
    {
        lock (writer.Sync)
            return writer.Conversation.BrainBeliefs.Beliefs(
                       LearningPrefix.Length + 1,
                       topic,
                       offset).Select(row => (object)new
                       {
                           id = row.Id,
                           run = row.Run,
                           events = JsonSerializer.Deserialize<string[]>(row.Events),
                           belief = row.Belief,
                           opposed = JsonSerializer.Deserialize<string[]>(row.Opposed ?? "[]"),
                           state = row.State,
                       }).ToList().ToArray();
    }
}
