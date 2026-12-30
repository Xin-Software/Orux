using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Learning;

/// <summary>Provides belief revision operations.</summary>
public sealed class BeliefRevision
{
    private readonly ICommandBus commands;
    private readonly IConversationReader conversationData;
    private readonly Catalog Catalog;

    internal BeliefRevision(
        ICommandBus commands,
        IConversationReader conversationData,
        Catalog Catalog)
    {
        this.commands = commands;
        this.conversationData = conversationData;
        this.Catalog = Catalog;
    }

    internal const string LearningPrefix = " consolidate ";

    internal static bool IsLearning(string id) =>
        id.StartsWith(LearningPrefix, StringComparison.Ordinal);

    internal static string[] EvidenceIds(JsonElement data, string key)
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
}
