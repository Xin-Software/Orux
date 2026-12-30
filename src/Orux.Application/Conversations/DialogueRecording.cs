using Orux.Core;
using System.Text.Json;

namespace Orux.Application.Conversations;

internal sealed class DialogueRecording(
    IConversationStore conversationData,
    Catalog Catalog,
    DialogueIndex Memory)
{
    internal void RecordDialogue(BrainReceipt item, string version)
    {
        if (Catalog.DesignFor(version)?.Rows.Any(
            row => row.Kind == "Agent records"
                && row.Configuration?.TryGetValue("method", out JsonElement method) == true
                && method.GetString() == "orientSubject") != true)
            return;
        conversationData.RecordDialogue(item.EventId, item.ConversationId);
        Memory.IndexDialogueLinks();
    }
}
