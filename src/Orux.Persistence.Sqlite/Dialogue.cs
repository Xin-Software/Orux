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
                && method.GetString() == "orientDialogue"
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
        CommitCheckpoint(item);
    }

    internal object[] RecentTurns(BrainReceipt item, int limit, int remaining)
    {
        lock (writer.Sync)
        {
            string? route = HasExplicitRoute(item.EventId) ? RouteFocus(item).Item1 : null;
            var turns = new List<object>();
            foreach (var turn in writer.ReadRows(
                """
                SELECT d.event,b.message,b.reply FROM dialogue_turns d
                JOIN brain_inbox b USING(event)
                WHERE d.thread=$0 AND d.route IS $1 AND b.state='handled'
                ORDER BY d.seq DESC LIMIT $2
                """,
                row => new
                {
                    eventId = row.GetString(0),
                    message = row.GetString(1),
                    reply = row.GetString(2),
                },
                item.ConversationId,
                route,
                limit
            ))
            {
                remaining -= Capacity.SerializedSize(turn) + 1;
                if (remaining < 0)
                    break;
                turns.Add(turn);
            }
            turns.Reverse();
            return turns.ToArray();
        }
    }
}
