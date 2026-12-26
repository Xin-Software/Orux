using Orux.Application;
using System.Text.Json.Nodes;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.DiscoveryCycle;
using static Orux.Persistence.Sqlite.MemoryRecallIndex;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EffortHistory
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
            int limit = Math.Min(
                8,
                writer.Queries.Get<
                    ActivationQuery,
                    (BrainReceipt Item, BrainSettings Settings, bool External)>(
                        new ActivationQuery(item.RunId!)).Value.Settings.RecallLimit);
            if (limit == 0)
                return null;
            List<string> matches = Documents.MatchDocuments(new("local", true), topic, out _);
            IEnumerable<StoredDocument> candidates = matches
                .Distinct().Select(id => Documents.ReadDocument("local", id))
                .Where(d => d.EvidenceEvents != null);
            StoredDocument[] documents = FitEvidence(candidates, limit, 8192);
            Personal.RecordLearningReads(item, documents);
            string[] events = documents.SelectMany(d => d.EvidenceEvents!)
                .Distinct().Take(64).ToArray();
            return new { topic, documents, experiences = RelatedEpisodes(topic, events, limit) };
        }
    }

    private List<object> RelatedEpisodes(string topic, string[] events, int limit) =>
        writer.Conversation.FocusEpisodes.RelatedEpisodes(
            JsonSerializer.Serialize(events),
            topic,
            limit).Select(row => (object)new
            {
                eventId = row.Event,
                contextId = row.Focus,
                runId = row.Run,
                message = row.Message,
                reply = row.Reply,
                truncated = row.Truncated,
            }).ToList();

    internal string[] DiscoverySources(
        Discovery change,
        string[] events,
        bool requireCurrent = true)
    {
        if (change.Sources is not { } selection)
            return events;
        if (selection.Length is 0 or > 32 || (requireCurrent && !selection.Intersect(events).Any()))
            throw new ApiError(422, "invalid_evidence");
        string[] prior = selection.Except(events).ToArray();
        if (writer.Conversation.FocusEpisodes.ReadDiscoverySources(
                JsonSerializer.Serialize(prior)) is not long count || count != prior.Length)
            throw new ApiError(422, "invalid_evidence");
        return selection.Distinct().ToArray();
    }
}

internal sealed record RelatedExperiencesQuery(
    BrainReceipt Item,
    JsonObject Request) : IQuery<object?>;

internal sealed class RelatedExperiencesHandler(
    EffortHistory ledger) : QueryHandler<RelatedExperiencesQuery, object?>
{
    /// <inheritdoc />
    protected override object? Execute(RelatedExperiencesQuery request) =>
        ledger.RelatedExperiences(request.Item, request.Request);
}
