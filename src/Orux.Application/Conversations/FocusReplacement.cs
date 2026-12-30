using Orux.Core;
using System.Text.Json;
using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.Conversations;

internal sealed class FocusReplacement(
    IConversationStore conversationData,
    ConversationAttentionReader attentionReader,
    Catalog Catalog,
    ITransactionPreview preview,
    DecisionJournal Journal,
    ProcedureAuthorityReader authorityReader,
    AttentionCapacity capacity)
{
    // The caller commits learning and replacement in the same write transaction.
    internal void ReplaceFocus(Replacement replacement, BrainReceipt? active = null)
    {
        (string id, long expected, string level, string summary, string[] events) = replacement;
        bool includesCurrent = active != null && events.LastOrDefault() == active.EventId;
        if (includesCurrent)
            CheckpointExperience(active!, id);
        else if (active != null && attentionReader.SelectedSubject(active, id))
            EnsureSubject(active, id);
        VerifyReplacement(id, expected, active?.EventId);
        ValidateRepresentation(level, summary);
        List<string> pending = conversationData.ReplaceFocus(id);
        if (includesCurrent)
            pending.Add(active!.EventId);
        if (!ConversationFocus.AcceptsCheckpoint(level, pending, events))
            throw new ApiError(409, "invalid_checkpoint");
        conversationData.ReplaceFocus(
            id,
            JsonSerializer.Serialize(events),
            level);
        capacity.StoreRepresentation(id, level, summary);
        capacity.VerifyDetailLimit();
    }

    private void ValidateRepresentation(string level, string summary)
    {
        if (!ConversationFocus.ValidRepresentation(level, summary))
            throw new ApiError(422, "invalid_representation");
        Catalog.Secrets.Reject(summary);
    }

    // Carry the checkpoint across recovery without recording a proposal as a settled reply.
    private void CheckpointExperience(BrainReceipt item, string id)
    {
        if (!attentionReader.SelectedSubject(item, id) || Journal.Decision(item) == null)
            throw new ApiError(409, "invalid_checkpoint");
        if (!authorityReader.ProcedureCommitted(item.RunId!))
        {
            preview.Preview(() =>
            Journal.ApplyCommitments(item, BrainDisposition.Read(Journal.Decision(item)!)));
        }
        conversationData.MarkEvaluated(item.EventId);
        EnsureSubject(item, id);
    }

    private void EnsureSubject(BrainReceipt item, string id) =>
        conversationData.EnsureSubject(
            id,
            conversationData.Focus(item).Objective,
            Now());

    internal void VerifyReplacement(string id, long expected, string? activeEvent = null)
    {
        if (!conversationData.MatchesSummary(id, expected))
            throw new ApiError(409, "context_changed");
        if (conversationData.HasFocusPin(id, activeEvent))
            throw new ApiError(409, "context_active");
    }
}
