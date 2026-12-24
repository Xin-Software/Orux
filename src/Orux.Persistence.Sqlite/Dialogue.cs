using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private void RecordDialogue(BrainReceipt item, string version)
    {
        if (Catalog.DesignFor(version)?.Rows.Any(
            row => row.Kind == "Agent records"
                && row.Configuration?.TryGetValue("method", out JsonElement method) == true
                && method.GetString() == "orientSubject"
        ) != true)
            return;
        writer.Exec(
            """
            INSERT OR IGNORE INTO dialogue_turns(event,thread,route)
            SELECT event,$1,CASE WHEN routed THEN focus END FROM focus_pins
            WHERE event=$0 AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions WHERE event=$0)
            """,
            item.EventId,
            item.ConversationId
        );
        IndexDialogueLinks();
    }
}
