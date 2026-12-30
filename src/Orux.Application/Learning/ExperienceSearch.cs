using static Orux.Application.Recall.EvidenceSelection;
using static Orux.Application.Exploration.DiscoveryEvents;
using Orux.Core;
using System.Text.Json.Nodes;
using System.Text.Json;
using static Orux.Application.Brain.BrainInbox;

namespace Orux.Application.Learning;

internal sealed class ExperienceSearch(
    ILedgerSynchronization synchronization,
    DocumentLibrary Documents,
    LearningReads learningReads,
    IConversationReader conversationData,
    ActivationReader activation)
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
        lock (synchronization.Sync)
        {
            int limit = Math.Min(
                8,
                activation.Read(new ActivationQuery(item.RunId!)).Item2.RecallLimit);
            if (limit == 0)
                return null;
            List<string> matches = Documents.MatchDocuments(new("local", true), topic, out _);
            IEnumerable<StoredDocument> candidates = matches
                .Distinct().Select(id => Documents.ReadDocument("local", id))
                .Where(d => d.EvidenceEvents != null);
            StoredDocument[] documents = FitEvidence(candidates, limit, 8192);
            learningReads.RecordLearningReads(item, documents);
            string[] events = documents.SelectMany(d => d.EvidenceEvents!)
                .Distinct().Take(64).ToArray();
            return new { topic, documents, experiences = RelatedEpisodes(topic, events, limit) };
        }
    }

    private List<object> RelatedEpisodes(string topic, string[] events, int limit) =>
        conversationData.RelatedEpisodes(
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
}
