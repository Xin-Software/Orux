using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteConversation(SqliteWriteContext writer, Catalog catalog)
{
    // Only an explicit route partitions dialogue. The current subject can change mid-turn.
    internal string? Route(string eventId) =>
        writer.Conversation.FocusPins.ReadRoute(eventId) as string;
    // Positions are immutable within a conversation and route. Never duplicate source text.
    internal void Initialize() => writer.Write(
        () =>
        {
            if (writer.Scalar(
                "SELECT 1 FROM sqlite_master WHERE name='dialogue_positions'") != null)
                return false;
            writer.Execute(
                """
                CREATE TABLE dialogue_positions(
                    seq INTEGER PRIMARY KEY REFERENCES dialogue_turns(seq) ON DELETE CASCADE,
                    thread TEXT NOT NULL, route TEXT, position INTEGER NOT NULL);
                CREATE INDEX dialogue_position ON dialogue_positions(thread,route,position);
                INSERT INTO dialogue_positions
                SELECT seq,thread,route,row_number() OVER(PARTITION BY thread,route ORDER BY seq)
                FROM dialogue_turns;
                CREATE TRIGGER position_dialogue AFTER INSERT ON dialogue_turns BEGIN
                    INSERT INTO dialogue_positions
                    SELECT NEW.seq,NEW.thread,NEW.route,coalesce(max(position),0)+1
                    FROM dialogue_positions WHERE thread=NEW.thread AND route IS NEW.route;
                END;
                CREATE TABLE work_drafts(
                    run TEXT PRIMARY KEY,body TEXT NOT NULL,expected INTEGER NOT NULL,route TEXT);
                CREATE TABLE work_checkpoints(
                    seq INTEGER PRIMARY KEY REFERENCES dialogue_turns(seq) ON DELETE CASCADE,
                    thread TEXT NOT NULL,route TEXT,body TEXT NOT NULL);
                CREATE INDEX work_scope ON work_checkpoints(thread,route,seq);
                CREATE TRIGGER abandon_draft AFTER UPDATE OF state ON brain_inbox
                WHEN NEW.state NOT IN ('running','handled') BEGIN
                    DELETE FROM work_drafts WHERE run=OLD.run;
                END;
                """);
            return true;
        });

    private const int BlockSize = 4;

    internal bool ClosedBlock(string origin) =>
        writer.Conversation.DialoguePositions.ReadClosedBlock(
                                origin,
                                BlockSize) != null;

    private sealed record Extract(string EventId, string Message, string Reply);

    // Leaf summaries excerpt each exchange. Older pairs retain the edges of both children.
    private List<Extract> ExtractBlock(string thread, string? route, long end, long size)
    {
        long start = end - size + 1;
        long middle = start + size / 2;
        return writer.Conversation.DialoguePositions.ExtractBlock(
                   thread,
                   route,
                   start,
                   middle - 1,
                   middle,
                   end).Select(r => new Extract(
                       r.Event,
                       RunStore.Excerpt(r.Message, 96),
                       RunStore.Excerpt(r.Reply, 64))).ToList();
    }

    internal object? DiscoveryBlock(BrainReceipt item)
    {
        var scope =
            writer.Discovery.DiscoveryItems.DiscoveryBlock(item.RunId, BlockSize).Select(r => new
            {
                Thread = r.Thread,
                Route = r.Route,
                End = r.Position,
            }).SingleOrDefault();
        return scope == null ? null
            : ExtractBlock(scope.Thread, scope.Route, scope.End, BlockSize);
    }

    internal object[] Blocks(BrainReceipt item, int recent)
    {
        lock (writer.Sync)
        {
            string thread = item.ConversationId;
            string? route = Route(item.EventId);
            long count = (long)writer.Conversation.DialoguePositions.ReadBlocks(thread, route)!;
            long end = (count - recent) / BlockSize * BlockSize;
            var blocks = new List<object>();
            while (end >= BlockSize && blocks.Count < 6)
            {
                long size = BlockSize;
                if (blocks.Count > 0)
                    while (end % (size * 2) == 0)
                        size *= 2;
                List<Extract> sources = ExtractBlock(thread, route, end, size);
                blocks.Add(new { start = end - size + 1, end, sources });
                end -= size;
            }
            blocks.Reverse();
            return blocks.ToArray();
        }
    }

    internal object[] RecentTurns(BrainReceipt item, int limit, int remaining)
    {
        lock (writer.Sync)
        {
            string? route = Route(item.EventId);
            var turns = new List<object>();
            foreach (var turn in writer.Conversation.DialogueTurns.RecentTurns(
                                item.ConversationId,
                                route,
                                limit).Select(row => new
                                {
                                    eventId = row.Event,
                                    message = row.Message,
                                    reply = row.Reply,
                                }))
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
