using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerConversation
{
    /// <summary>Builds a draft checkpoint.</summary>
    public object DraftCheckpoint(BrainReceipt item, string body, long expected)
    {
        if (!BrainInbox.IsOperatorEvent(item.EventId))
            throw new ApiError(403, "operator_required");
        if (body.Length > 2048)
            throw new ApiError(422, "checkpoint_too_long");
        catalog.Secrets.Reject(body);
        return commands.Send<DraftCheckpointCommand, object>(
            new DraftCheckpointCommand(item, body, expected)).Require();
    }

    internal void CommitCheckpoint(BrainReceipt item)
    {
        if (conversationData.GetExpectedByRun(item.RunId)
            is long expected && expected ==
            (CurrentCheckpoint(item)?.Revision
                ?? 0))
            SaveCheckpoint(item);
        conversationData.DiscardCheckpointDraft(item.RunId);
    }

    private void SaveCheckpoint(BrainReceipt item)
    {
        conversationData.SaveCheckpoint(item.EventId);
    }

    internal sealed record CheckpointNote(string EventId, string Body, long Revision);

    internal CheckpointNote? CurrentCheckpoint(BrainReceipt item)
    {
        string? route = Route(item.EventId);
        return conversationData.CurrentCheckpoint(item.ConversationId, route)
            .Select(r => new CheckpointNote(r.Event, r.Body, r.Position)).SingleOrDefault();
    }

    CheckpointNote? IConversationProjection.CurrentCheckpoint(BrainReceipt item) =>
        CurrentCheckpoint(item);
}
