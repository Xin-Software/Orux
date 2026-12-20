using System.Text;
using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private sealed record AttentionLimit(long Contexts, long DetailBytes);
    private sealed record Episode(string EventId, string Message, string Reply);
    private sealed record Focus(
        string Id,
        string Objective,
        long Revision,
        string Level,
        long DetailBytes,
        string Cue
    );

    private void InitializeAttention() => writer.Exec(
        """
        CREATE TABLE IF NOT EXISTS attention_limits(
            id INTEGER PRIMARY KEY CHECK(id=1),contexts INTEGER,bytes INTEGER
        );
        INSERT OR IGNORE INTO attention_limits VALUES(1,32,1048576);
        CREATE TABLE IF NOT EXISTS focus_routes(thread TEXT PRIMARY KEY,focus TEXT,objective TEXT);
        CREATE TABLE IF NOT EXISTS focus_pins(
            event TEXT PRIMARY KEY REFERENCES brain_inbox(event),focus TEXT,objective TEXT
        );
        CREATE TABLE IF NOT EXISTS working_memory(
            id TEXT PRIMARY KEY,objective TEXT,revision INTEGER,level TEXT,
            visits INTEGER,last_use TEXT,activity INTEGER,cue TEXT
        );
        CREATE TABLE IF NOT EXISTS focus_episodes(
            event TEXT PRIMARY KEY REFERENCES brain_inbox(event),focus TEXT,seq INTEGER,
            detail INTEGER,processed INTEGER DEFAULT 0
        );
        CREATE INDEX IF NOT EXISTS episode_focus ON focus_episodes(focus,seq);
        CREATE VIEW IF NOT EXISTS focus_usage AS
            SELECT id,objective,revision,level,cue,visits,last_use,activity,
                coalesce((SELECT sum(detail) FROM focus_episodes WHERE focus=id),0)
                +octet_length(cue)+octet_length(objective) AS size FROM working_memory;
        """
    );

    internal object WorkingContexts()
    {
        lock (writer.Sync)
            return writer.Rows(
                """
                SELECT id,objective,revision,level,size,cue FROM focus_usage
                WHERE level!='retired' ORDER BY activity DESC
                """,
                r => new Focus(
                    r.GetString(0),
                    r.GetString(1),
                    r.GetInt64(2),
                    r.GetString(3),
                    r.GetInt64(4),
                    r.GetString(5)
                )
            );
    }

    private AttentionLimit LimitsForAttention() => writer.Rows(
        "SELECT contexts,bytes FROM attention_limits",
        r => new AttentionLimit(r.GetInt64(0), r.GetInt64(1))
    ).Single();

    internal object LimitAttention(long contexts, long bytes) => writer.Write(
        () =>
        {
            if (contexts is < 1 or > 512 || bytes is < 4096 or > 16777216)
                throw new ApiError(422, "invalid_attention_limit");
            writer.Exec("UPDATE attention_limits SET contexts=$0,bytes=$1", contexts, bytes);
            FitAttention(null);
            return LimitsForAttention();
        }
    );

    internal object FocusConversation(string thread, string id, string objective)
    {
        Catalog.Secrets.Reject(objective);
        return writer.Write(
            () =>
            {
                writer.Exec(
                    "INSERT OR REPLACE INTO focus_routes VALUES($0,$1,$2)",
                    thread,
                    id,
                    objective
                );
                return new { conversationId = thread, contextId = id };
            }
        );
    }

    private (string Id, string Objective) RouteFocus(BrainReceipt item)
    {
        const string lookup = "SELECT focus,objective FROM focus_pins WHERE event=$0";
        if (writer.Scalar(lookup, item.EventId) == null)
            writer.Write(
                () => writer.Exec(
                    """
                    INSERT INTO focus_pins
                    SELECT $0,coalesce(focus,$1),coalesce(objective,$2)
                    FROM (SELECT 1) LEFT JOIN focus_routes ON thread=$1
                    """,
                    item.EventId,
                    item.ConversationId,
                    Excerpt(item.Text, 128)
                )
            );
        return writer.Rows(
            lookup,
            r => (r.GetString(0), r.GetString(1)),
            item.EventId
        ).Single();
    }

    private static string Excerpt(string text, int limit) =>
        text.Length <= limit ? text : string.Concat(text.EnumerateRunes().Take(limit)) + "…";

    private object Attention(BrainReceipt item, int limit)
    {
        (string id, string objective) = RouteFocus(item);
        string cue = writer.Scalar(
            "SELECT cue FROM working_memory WHERE id=$0 AND level!='retired'",
            id
        ) as string ?? "";
        List<Episode> history = writer.Rows(
            """
            SELECT b.event,b.message,b.reply FROM focus_episodes e
            JOIN brain_inbox b ON b.event=e.event
            WHERE e.focus=$0 AND e.detail>0 ORDER BY e.seq DESC LIMIT $1
            """,
            r => new Episode(r.GetString(0), r.GetString(1), r.GetString(2)),
            id,
            limit
        );
        int budget = Math.Min(Capacity.Current.ValueBytes, Capacity.Current.RequestBytes) / 3;
        int used = 0;
        Episode[] turns = history.TakeWhile(
            turn => (used += JsonSerializer.SerializeToUtf8Bytes(turn).Length) <= budget
        ).Reverse().ToArray();
        return new { id, objective, cue, turns };
    }

    private void RecordEpisode(BrainReceipt item, string reply)
    {
        (string id, string objective) = RouteFocus(item);
        writer.Exec(
            """
            INSERT INTO working_memory VALUES($0,$1,1,'detailed',1,$2,
                (SELECT seq FROM brain_inbox WHERE event=$3),'')
            ON CONFLICT(id) DO UPDATE SET revision=revision+1,level='detailed',
                visits=visits+1,last_use=$2,activity=excluded.activity,
                objective=CASE WHEN level='retired' THEN $1 ELSE objective END
            """,
            id,
            objective,
            Now(),
            item.EventId
        );
        writer.Exec(
            """
            INSERT INTO focus_episodes(event,focus,seq,detail)
            SELECT event,$1,seq,octet_length(message)+octet_length($2)
            FROM brain_inbox WHERE event=$0
            """,
            item.EventId,
            id,
            reply
        );
        FitAttention(id);
    }

    private void FitAttention(string? current)
    {
        AttentionLimit limits = LimitsForAttention();
        while (writer.Scalar(
            """
            SELECT 1 FROM (SELECT count(*) AS n,sum(size) AS bytes FROM focus_usage
                WHERE level!='retired') WHERE n>$0 OR bytes>$1
            """,
            limits.Contexts,
            limits.DetailBytes
        ) != null)
        {
            string? victim = writer.Scalar(
                """
                SELECT id FROM focus_usage WHERE level!='retired' AND id IS NOT $0
                ORDER BY activity + min(visits,10) - (julianday('now')-julianday(last_use))
                LIMIT 1
                """,
                current
            ) as string;
            if (victim == null)
            {
                if (current == null || !ReduceFocus(current, false))
                    throw new ApiError(409, "attention_capacity");
            }
            else
                ReduceFocus(victim, true);
        }
    }

    internal object CompactFocus(string id, long expected) => writer.Write(
        () =>
        {
            object? revision = writer.Scalar("SELECT revision FROM working_memory WHERE id=$0", id);
            if (revision is not long actual || actual != expected)
                throw new ApiError(409, "context_changed");
            if (!ReduceFocus(id, true))
                throw new ApiError(409, "context_retired");
            return WorkingContexts();
        }
    );

    private bool ReduceFocus(string id, bool allowRetirement)
    {
        string? level = writer.Scalar(
            "SELECT level FROM working_memory WHERE id=$0",
            id
        ) as string;
        string? next = level switch
        {
            "detailed" => "reduced",
            "reduced" => "condensed",
            "condensed" when allowRetirement => "retired",
            _ => null,
        };
        if (next == null)
            return false;
        Episode? last = writer.Rows(
            """
            SELECT b.event,b.message,b.reply FROM focus_episodes e JOIN brain_inbox b
            ON b.event=e.event WHERE focus=$0 ORDER BY e.seq DESC LIMIT 1
            """,
            r => new Episode(r.GetString(0), r.GetString(1), r.GetString(2)),
            id
        ).SingleOrDefault();
        if (last == null)
            throw new ApiError(409, "missing_episode");
        string cue = next == "retired" ? "" :
            Excerpt(last.Message, 128) + " → " + Excerpt(last.Reply, 256);
        writer.Exec(
            """
            UPDATE focus_episodes SET detail=0,processed=1 WHERE focus=$0 AND event IS NOT $1
            """,
            id,
            next == "reduced" ? last.EventId : null
        );
        writer.Exec(
            "UPDATE working_memory SET level=$1,cue=$2,revision=revision+1 WHERE id=$0",
            id,
            next,
            cue
        );
        return true;
    }
}
