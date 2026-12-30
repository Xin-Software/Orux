using static Orux.Application.Exploration.DiscoveryEvents;
using System.Text.Json;
using static Orux.Application.Brain.BrainInbox;

namespace Orux.Application.Commitments;

internal sealed class ExperimentReviewsReader(
    IDiscoveryReader discoveryData,
    IPromiseReader promiseData,
    ILedgerSynchronization synchronization)
{
    internal string? ExperimentReference(BrainReceipt item)
    {
        if (!IsDiscovery(item.EventId))
            return null;
        lock (synchronization.Sync)
            return discoveryData.ReadExperimentReference(item.RunId);
    }

    internal ActivePrediction[] ActivePredictions(BrainReceipt item, string? subject)
    {
        if (!IsOperatorEvent(item.EventId))
            return [];
        lock (synchronization.Sync)
            return promiseData.ActivePredictions(
                       item.EventId,
                       item.ConversationId,
                       subject).Select(row => new ActivePrediction(
                           row.Id,
                           JsonSerializer.Deserialize<JsonElement>(row.Proposal))).ToArray();
    }
}
