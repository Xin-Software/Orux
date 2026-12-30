using static Orux.Application.Conversations.FocusHistory;
using Orux.Core;
using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.Conversations;

internal sealed class AttentionCapacity(
    IConversationStore conversationData,
    ConversationAttentionReader attentionReader,
    DecisionJournal Journal,
    DiscoveryQueue discoveryQueue)
{
    internal void VerifyDetailLimit()
    {
        AttentionLimit limits = attentionReader.Limits();
        if (OverCapacity(limits))
            throw new ApiError(409, "attention_capacity");
    }

    private bool OverCapacity(AttentionLimit limits) =>
        conversationData.ExceedsCapacity(limits.Contexts, limits.DetailBytes);

    internal void RecordEpisode(BrainReceipt item, string reply, bool emergency)
    {
        if (!attentionReader.HasSubject(item.EventId))
            return;
        (string id, string objective) = conversationData.Focus(item);
        // Allocate in settlement order. Arrival order can differ after a deferral.
        conversationData.RecordEpisode(
            item.EventId,
            id,
            reply,
            Now(),
            objective);
        FitAttention(id, emergency);
    }

    internal void FitAttention(string? current, bool emergency = true)
    {
        AttentionLimit limits = attentionReader.Limits();
        while (OverCapacity(limits))
        {
            if (!emergency)
                throw new ApiError(409, "attention_capacity");
            string? victim = conversationData.ReadFitAttention(current);
            if (victim == null)
            {
                if (current == null || !ReduceFocus(current, false))
                    throw new ApiError(409, "attention_capacity");
            }
            else
                ReduceFocus(victim, true);
        }
    }

    internal bool ReduceFocus(string id, bool allowRetirement)
    {
        string? level = conversationData.GetLevelById(id);
        string? next = ConversationFocus.Reduce(level, allowRetirement);
        if (next == null)
            return false;
        conversationData.ReduceFocus(id, next);
        StoreRepresentation(id, next, EmergencyCue(id, next));
        return true;
    }

    internal void StoreRepresentation(string id, string level, string summary)
    {
        conversationData.SaveSummary(id, level, summary);
        discoveryQueue.OfferReduction(id);
        Journal.CapacityChanged();
        if (level == "retired")
            conversationData.ArchiveFocus(id);
    }

    // A bounded preview preserves navigation under hard limits without marking evidence read.
    private string EmergencyCue(string id, string level)
    {
        if (level == "retired")
            return "";
        // Prefer an interpreted cue when the current generation already has one.
        if (conversationData.ReadEmergencyCue(id) is string summary)
            return Excerpt(summary, 512);
        List<string> excerpts = conversationData.EmergencyCue(
                                id,
                                level == "reduced" ? 4 : 2);
        excerpts.Reverse();
        return string.Join("\n", excerpts);
    }
}
