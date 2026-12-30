using Orux.Core;
using System.Text.Json;
using static Orux.Application.Learning.BeliefRevision;

namespace Orux.Application.Learning;

internal sealed class BeliefRevisionReader(
    IConversationReader conversationData,
    IPromiseReader promiseData,
    ILedgerSynchronization synchronization,
    Catalog Catalog)
{
    internal Belief[] RecallBeliefs(string text, int limit) =>
        limit <= 0 ? [] : conversationData.RecallBeliefs(text, limit)
            .Select(row => new Belief(
                row.Topic,
                row.Run,
                row.Reply,
                row.Event[LearningPrefix.Length..])).ToList().ToArray();

    internal LearningEpisode[] Experiences(string id) =>
        !IsLearning(id) ? [] : conversationData.Experiences(id)
        .Select(row => new LearningEpisode(
            row.Event,
            row.Focus,
            row.Run,
            row.Created,
            row.Excerpt,
            row.Prediction,
            row.Evaluation,
            row.Observation,
            row.Confidence,
            row.DesiredOutcome,
            RelatedPredictions(row.Event))).ToArray();

    private List<RelatedPrediction> RelatedPredictions(string eventId) =>
        promiseData.RelatedPredictions(eventId).Select(row => new RelatedPrediction(
            row.Id,
            row.Prediction,
            row.Confidence,
            row.Evaluation,
            row.Observation,
            row.DesiredOutcome)).ToList();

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
        lock (synchronization.Sync)
            if (opposed.Except(ExperienceIds(id)).Any())
                throw new ApiError(422, "invalid_evidence");
        return JsonSerializer.Serialize(new { belief, opposed });
    }

    internal IEnumerable<string> ExperienceIds(string id) =>
        conversationData.ExperienceIds(id);
}
