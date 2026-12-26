using static Orux.Persistence.Sqlite.SqliteConversation;
using Orux.Application;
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
                "SELECT 1 FROM sqlite_master WHERE name='work_drafts'") != null)
                return false;
            writer.Execute(
                """
                CREATE INDEX IF NOT EXISTS dialogue_position
                    ON dialogue_turns(thread,route,position);
                WITH ranked AS (
                    SELECT seq,row_number() OVER(PARTITION BY thread,route ORDER BY seq) AS n
                    FROM dialogue_turns
                )
                UPDATE dialogue_turns SET position=(SELECT n FROM ranked WHERE
                    seq=dialogue_turns.seq)
                WHERE position IS NULL;
                CREATE TRIGGER position_dialogue AFTER INSERT ON dialogue_turns BEGIN
                    UPDATE dialogue_turns SET position=(
                        SELECT coalesce(max(position),0)+1 FROM dialogue_turns
                        WHERE thread=NEW.thread AND route IS NEW.route
                    ) WHERE seq=NEW.seq;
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

    internal const int BlockSize = 4;

    internal bool ClosedBlock(string origin) =>
        writer.Conversation.DialogueTurns.ReadClosedBlock(
                                origin,
                                BlockSize) != null;

    internal sealed record Extract(string EventId, string Message, string Reply);

    // Leaf summaries excerpt each exchange. Older pairs retain the edges of both children.
    internal List<Extract> ExtractBlock(string thread, string? route, long end, long size)
    {
        long start = end - size + 1;
        long middle = start + size / 2;
        return writer.Conversation.DialogueTurns.ExtractBlock(
                   thread,
                   route,
                   start,
                   middle - 1,
                   middle,
                   end).Select(r => new Extract(
                       r.Event,
                       ConversationAttention.Excerpt(r.Message, 96),
                       ConversationAttention.Excerpt(r.Reply, 64))).ToList();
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
}

internal sealed record BlocksQuery(BrainReceipt Item, int Recent)
    : IQuery<object[]>;

internal sealed class BlocksHandler(
    SqliteWriteContext writer,
    SqliteConversation ledger)
    : QueryHandler<BlocksQuery, object[]>
{
    /// <inheritdoc />
    protected override object[] Execute(BlocksQuery message)
    {
        lock (writer.Sync)
        {
            string thread = message.Item.ConversationId;
            string? route = ledger.Route(message.Item.EventId);
            long count = (long)writer.Conversation.DialogueTurns.ReadBlocks(thread, route)!;
            long end = (count - message.Recent) / BlockSize * BlockSize;
            var blocks = new List<object>();
            while (end >= BlockSize && blocks.Count < 6)
            {
                long size = BlockSize;
                if (blocks.Count > 0)
                    while (end % (size * 2) == 0)
                        size *= 2;
                List<Extract> sources = ledger.ExtractBlock(thread, route, end, size);
                blocks.Add(new { start = end - size + 1, end, sources });
                end -= size;
            }
            blocks.Reverse();
            return blocks.ToArray();
        }
    }
}

internal sealed record RecentTurnsQuery(
    BrainReceipt Item,
    int Limit,
    int Remaining)
    : IQuery<object[]>;

internal sealed class RecentTurnsHandler(
    SqliteWriteContext writer,
    SqliteConversation ledger)
    : QueryHandler<RecentTurnsQuery, object[]>
{
    /// <inheritdoc />
    protected override object[] Execute(RecentTurnsQuery message)
    {
        int remaining = message.Remaining;
        lock (writer.Sync)
        {
            string? route = ledger.Route(message.Item.EventId);
            var turns = new List<object>();
            foreach (var turn in writer.Conversation.DialogueTurns.RecentTurns(
                                message.Item.ConversationId,
                                route,
                                message.Limit).Select(row => new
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
