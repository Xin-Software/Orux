using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

/// <summary>Provides belief revision operations.</summary>
public sealed class BeliefRevision : IBeliefRevisionProjection
{
    private readonly ICommandBus commands;
    private readonly IConversationReader conversationData;
    private readonly IPromiseReader promiseData;
    private readonly ILedgerSynchronization synchronization;
    private readonly Catalog Catalog;

    internal BeliefRevision(
        ICommandBus commands,
        IConversationReader conversationData,
        IPromiseReader promiseData,
        ILedgerSynchronization synchronization,
        Catalog Catalog)
    {
        this.commands = commands;
        this.conversationData = conversationData;
        this.promiseData = promiseData;
        this.synchronization = synchronization;
        this.Catalog = Catalog;
    }

    internal const string LearningPrefix = " consolidate ";

    internal static bool IsLearning(string id) =>
        id.StartsWith(LearningPrefix, StringComparison.Ordinal);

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

    /// <summary>Consolidates remembered evidence.</summary>
    public object Consolidate(string topic, JsonElement data)
    {
        Catalog.Secrets.Reject(topic);
        string[] ids = EvidenceIds(data, "events");
        if (ids.Length < 2)
            throw new ApiError(422, "invalid_evidence");
        string events = JsonSerializer.Serialize(ids);
        return commands.Send<ConsolidateCommand, object>(
            new ConsolidateCommand(topic, events, ids)).Require();
    }

    internal void RequireNewEvidence(string topic, string events)
    {
        if (conversationData.HasPriorEvidence(topic))
            throw new ApiError(409, "belief_pending");
        if (conversationData.ReadRequireNewEvidence(events, topic) == null)
            throw new ApiError(409, "no_new_evidence");
    }

    internal sealed record Belief(string Topic, string Run, string Text, string Id);

    internal Belief[] RecallBeliefs(string text, int limit) =>
        limit <= 0 ? [] : conversationData.RecallBeliefs(text, limit)
            .Select(row => new Belief(
                row.Topic,
                row.Run,
                row.Reply,
                row.Event[LearningPrefix.Length..])).ToList().ToArray();

    internal object[] Experiences(string id) =>
        !IsLearning(id) ? [] : conversationData.Experiences(id)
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
        promiseData.RelatedPredictions(eventId).Select(row => new
        {
            id = row.Id,
            prediction = row.Prediction,
            confidence = row.Confidence,
            evaluation = row.Evaluation,
            observation = row.Observation,
            desiredOutcome = row.DesiredOutcome,
        }).ToList();

    string IBeliefRevisionProjection.CheckCandidate(string id, string reply)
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

    private IEnumerable<string> ExperienceIds(string id) =>
        conversationData.ExperienceIds(id);
}
