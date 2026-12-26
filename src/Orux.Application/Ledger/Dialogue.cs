using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class ConversationAttention
{
    internal void RecordDialogue(BrainReceipt item, string version)
    {
        if (Catalog.DesignFor(version)?.Rows.Any(
            row => row.Kind == "Agent records"
                && row.Configuration?.TryGetValue("method", out JsonElement method) == true
                && method.GetString() == "orientSubject") != true)
            return;
        writer.Conversation.DialogueTurns.InsertRecordDialogue(item.EventId, item.ConversationId);
        Memory.IndexDialogueLinks();
    }
}
