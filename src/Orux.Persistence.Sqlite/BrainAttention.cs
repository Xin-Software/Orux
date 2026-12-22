using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    internal sealed record AttentionLimit(long Contexts, long DetailBytes);
    private sealed record Episode(string EventId, string Message, string Reply);
    internal sealed record AccessPoint(long Seq, string EventId, string? At);
    internal sealed record Focus(
        string Id,
        string Objective,
        long Revision,
        string Level,
        long DetailBytes,
        string Cue,
        long Visits,
        string LastUse,
        long Intervening,
        long Pending,
        List<AccessPoint> Accesses,
        List<string> Responsibilities
    );

    private void InitializeAttention()
    {
        writer.Exec(
            """
            CREATE TABLE IF NOT EXISTS attention_limits(
                id INTEGER PRIMARY KEY CHECK(id=1),contexts INTEGER,bytes INTEGER
            );
            INSERT OR IGNORE INTO attention_limits VALUES(1,0,1048576);
            CREATE TABLE IF NOT EXISTS dialogue_turns(
                seq INTEGER PRIMARY KEY,event TEXT UNIQUE REFERENCES brain_inbox(event),
                thread TEXT NOT NULL,route TEXT
            );
            CREATE INDEX IF NOT EXISTS dialogue_order ON dialogue_turns(thread,route,seq);
            CREATE TABLE IF NOT EXISTS dialogue_exclusions(event TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS focus_routes(
                thread TEXT PRIMARY KEY,focus TEXT,objective TEXT
            );
            CREATE TABLE IF NOT EXISTS focus_pins(
                event TEXT PRIMARY KEY REFERENCES brain_inbox(event),focus TEXT,objective TEXT,
                selected_run TEXT,routed INTEGER DEFAULT 0,archived INTEGER DEFAULT 0,
                evaluated INTEGER DEFAULT 0
            );
            CREATE TABLE IF NOT EXISTS followup_subjects(
                work TEXT PRIMARY KEY,source TEXT NOT NULL REFERENCES brain_origins(run),
                focus TEXT,objective TEXT,archived INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS subject_active ON followup_subjects(focus)
                WHERE archived=0;
            CREATE TABLE IF NOT EXISTS working_memory(
                id TEXT PRIMARY KEY,objective TEXT,revision INTEGER,level TEXT,
                visits INTEGER,last_use TEXT,activity INTEGER,cue TEXT
            );
            CREATE TABLE IF NOT EXISTS focus_episodes(
                event TEXT PRIMARY KEY REFERENCES brain_inbox(event),focus TEXT,seq INTEGER,
                detail INTEGER,processed INTEGER DEFAULT 0,accessed TEXT,
                archived INTEGER DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS episode_focus ON focus_episodes(focus,seq);
            CREATE VIEW IF NOT EXISTS focus_usage AS
                SELECT id,objective,revision,level,cue,visits,last_use,activity,
                    coalesce((SELECT sum(detail) FROM focus_episodes WHERE focus=id),0)
                    +octet_length(cue)+octet_length(objective) AS size FROM working_memory;
            """
        );
        if (writer.Scalar(
            "SELECT 1 FROM pragma_table_info('focus_pins') WHERE name='selected_run'"
        ) == null)
            writer.Exec("ALTER TABLE focus_pins ADD COLUMN selected_run TEXT");
        if (writer.Scalar(
            "SELECT 1 FROM pragma_table_info('focus_pins') WHERE name='routed'"
        ) == null)
            writer.Write(
                () => writer.Exec(
                    """
                    ALTER TABLE focus_pins ADD COLUMN routed INTEGER DEFAULT 0;
                    ALTER TABLE focus_pins ADD COLUMN archived INTEGER DEFAULT 0;
                    UPDATE focus_pins SET routed=1 WHERE event IN (
                        SELECT event FROM brain_inbox b LEFT JOIN focus_routes r USING(thread)
                        WHERE b.state IN ('queued','deferred')
                        AND (focus_pins.focus!=b.thread OR focus_pins.focus=r.focus)
                    );
                    """
                )
            );
        if (writer.Scalar(
            "SELECT 1 FROM pragma_table_info('focus_pins') WHERE name='evaluated'"
        ) == null)
            writer.Exec("ALTER TABLE focus_pins ADD COLUMN evaluated INTEGER DEFAULT 0");
        // Legacy excerpts were mechanical. They never establish learning checkpoints.
        if (writer.Scalar(
            "SELECT 1 FROM pragma_table_info('focus_episodes') WHERE name='archived'"
        ) == null)
            writer.Write(
                () => writer.Exec(
                    """
                    ALTER TABLE focus_episodes ADD COLUMN accessed TEXT;
                    ALTER TABLE focus_episodes ADD COLUMN archived INTEGER DEFAULT 0;
                    UPDATE focus_episodes SET seq=rowid,processed=0;
                    UPDATE focus_episodes SET archived=1
                    WHERE focus IN (SELECT id FROM working_memory WHERE level='retired');
                    UPDATE working_memory SET activity=(
                        SELECT max(seq) FROM focus_episodes WHERE focus=id
                    );
                    DELETE FROM focus_routes WHERE focus IN
                        (SELECT id FROM working_memory WHERE level='retired');
                    DELETE FROM focus_pins WHERE focus IN
                        (SELECT id FROM working_memory WHERE level='retired')
                        AND event IN
                        (SELECT event FROM brain_inbox WHERE state IN ('queued','deferred'));
                    DROP TABLE IF EXISTS focus_reflections;
                    """
                )
            );
        writer.Exec(
            $$"""
            CREATE UNIQUE INDEX IF NOT EXISTS episode_order ON focus_episodes(seq);
            CREATE TEMP VIEW pending_obligations AS
                SELECT p.rowid AS seq,p.id,p.thread,p.proposal,o.event,
                    CASE WHEN s.work IS NULL THEN e.focus
                        WHEN s.archived=0 THEN s.focus END AS focus
                FROM brain_promises p JOIN brain_origins o ON o.run=p.source
                LEFT JOIN followup_subjects s ON s.work='{{ReviewPrefix}}'||p.id
                LEFT JOIN focus_episodes e ON e.event=o.event AND e.archived=0
                WHERE p.state IN ('open','queued');
            """
        );
    }

    // Orientation needs a few cues. Avoid per-subject access and obligation queries here.
    private const int RecentSubjects = 12;

    internal object AttentionCues(string? previous)
    {
        lock (writer.Sync)
        {
            var cues = writer.Rows(
                $"""
                SELECT id,objective,revision,substr(cue,1,128),
                    (SELECT count(*) FROM focus_episodes
                        WHERE focus=id AND processed=0 AND archived=0),
                    count(*) OVER (),sum(size) OVER ()
                FROM focus_usage WHERE level!='retired'
                ORDER BY id IS $0 DESC,activity DESC,id LIMIT {RecentSubjects}
                """,
                r => new
                {
                    id = r.GetString(0),
                    objective = r.GetString(1),
                    revision = r.GetInt64(2),
                    cue = r.GetString(3),
                    pending = r.GetInt64(4),
                    count = r.GetInt64(5),
                    bytes = r.GetInt64(6),
                },
                previous
            );
            return new
            {
                limits = LimitsForAttention(),
                count = cues.FirstOrDefault()?.count ?? 0,
                bytes = cues.FirstOrDefault()?.bytes ?? 0,
                older = cues.FirstOrDefault()?.count > RecentSubjects
                    ? OlderSubjects(previous) : null,
                contexts = cues.Select(
                    c => new { c.id, c.objective, c.revision, c.pending, c.cue }
                ),
            };
        }
    }

    // Surface older work outside the recent page. Age is a cue, never a retirement decision.
    private object OlderSubjects(string? previous) => writer.Rows(
        $"""
        WITH older AS (
            SELECT id,revision,level,visits,last_use,activity FROM working_memory
            WHERE level!='retired' ORDER BY id IS $0 DESC,activity DESC,id
            LIMIT -1 OFFSET {RecentSubjects}
        )
        SELECT id,revision,level,visits,last_use,
            (SELECT count(*) FROM focus_episodes
                WHERE focus=older.id AND processed=0 AND archived=0),
            EXISTS(SELECT 1 FROM pending_obligations p WHERE p.focus=older.id)
        FROM older ORDER BY activity,id LIMIT 3
        """,
        r => new
        {
            id = r.GetString(0),
            revision = r.GetInt64(1),
            level = r.GetString(2),
            visits = r.GetInt64(3),
            lastUse = r.GetString(4),
            pending = r.GetInt64(5),
            hasObligations = r.GetBoolean(6),
        },
        previous
    );

    internal long SubjectCount()
    {
        lock (writer.Sync)
            return (long)writer.Scalar(
                "SELECT count(*) FROM working_memory WHERE level!='retired'"
            )!;
    }

    internal List<Focus> WorkingContexts(
        long offset = 0,
        long limit = 64,
        string? previous = null
    )
    {
        if (offset < 0 || limit is < 1 or > 64)
            throw new ApiError(422, "invalid_context_page");
        lock (writer.Sync)
            return writer.Rows(
                """
                SELECT id,objective,revision,level,size,cue,visits,last_use,
                    (SELECT coalesce(max(seq),0) FROM focus_episodes)-activity,
                    (SELECT count(*) FROM focus_episodes
                        WHERE focus=id AND processed=0 AND archived=0)
                FROM focus_usage WHERE level!='retired' ORDER BY id IS $2 DESC,activity DESC,id
                LIMIT $0 OFFSET $1
                """,
                r => new Focus(
                    r.GetString(0),
                    r.GetString(1),
                    r.GetInt64(2),
                    r.GetString(3),
                    r.GetInt64(4),
                    r.GetString(5),
                    r.GetInt64(6),
                    r.GetString(7),
                    r.GetInt64(8),
                    r.GetInt64(9),
                    Accesses(r.GetString(0)),
                    Responsibilities(r.GetString(0))
                ),
                limit,
                offset,
                previous
            );
    }

    internal object FindSubjects(string query, long offset)
    {
        if (query.Length > 256 || offset < 0)
            throw new ApiError(422, "invalid_context_search");
        lock (writer.Sync)
        {
            var rows = writer.Rows(
                """
                SELECT id,objective,revision,substr(cue,1,128)
                FROM working_memory WHERE level!='retired'
                    AND (instr(lower(id),lower($0)) OR instr(lower(objective),lower($0))
                        OR instr(lower(cue),lower($0)))
                ORDER BY id LIMIT 13 OFFSET $1
                """,
                r => new
                {
                    id = r.GetString(0),
                    objective = r.GetString(1),
                    revision = r.GetInt64(2),
                    cue = r.GetString(3),
                },
                query,
                offset
            );
            return new { contexts = rows.Take(12), more = rows.Count > 12 };
        }
    }

    private List<AccessPoint> Accesses(string id) => writer.Rows(
        """
        SELECT seq,event,accessed FROM focus_episodes
        WHERE focus=$0 AND archived=0 ORDER BY seq DESC LIMIT 8
        """,
        r => new AccessPoint(r.GetInt64(0), r.GetString(1), Text(r, 2)),
        id
    );

    private List<string> Responsibilities(string id) => writer.Rows(
        """
        SELECT id FROM pending_obligations WHERE focus=$0 ORDER BY seq LIMIT 16
        """,
        r => r.GetString(0),
        id
    );

    internal AttentionLimit LimitsForAttention()
    {
        lock (writer.Sync)
            return writer.Rows(
                "SELECT contexts,bytes FROM attention_limits",
                r => new AttentionLimit(r.GetInt64(0), r.GetInt64(1))
            ).Single();
    }

    internal object LimitAttention(long contexts, long bytes) => writer.Write(
        () =>
        {
            if (contexts is < 0 or > int.MaxValue || bytes is < 4096 or > 16777216)
                throw new ApiError(422, "invalid_attention_limit");
            writer.Exec("UPDATE attention_limits SET contexts=$0,bytes=$1", contexts, bytes);
            FitAttention(null);
            CapacityChanged();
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

    private void PinFocus(string eventId, string thread, string message)
    {
        if (WorkKey(eventId, message) is string key)
        {
            PinFollowup(eventId, thread, key);
            return;
        }
        writer.Exec(
            """
            INSERT OR IGNORE INTO focus_pins(event,focus,objective,routed)
            SELECT $0,coalesce(focus,$1),coalesce(r.objective,$2),r.focus IS NOT NULL
            FROM (SELECT 1) LEFT JOIN focus_routes r ON thread=$1
            """,
            eventId,
            thread,
            Excerpt(message, 128)
        );
    }

    internal bool HasExplicitRoute(string eventId)
    {
        lock (writer.Sync)
            return writer.Scalar(
                "SELECT 1 FROM focus_pins WHERE event=$0 AND routed=1",
                eventId
            ) != null;
    }

    internal string? PreviousSubject(string thread)
    {
        lock (writer.Sync)
            return writer.Scalar(
                """
                SELECT e.focus FROM focus_episodes e JOIN brain_inbox b USING(event)
                WHERE b.thread=$0 AND e.archived=0 AND b.state='handled'
                    AND instr(b.event,' ')=0
                ORDER BY e.seq DESC LIMIT 1
                """,
                thread
            ) as string;
    }

    internal void SelectFocus(BrainReceipt item, string id, string? objective)
    {
        writer.Write(() => PinSelection(item, id, objective));
    }

    private bool PinSelection(BrainReceipt item, string id, string? objective)
    {
        Fields.Key(id);
        Catalog.Secrets.Reject(id);
        if (objective != null)
        {
            if (objective.Length > 256 || string.IsNullOrWhiteSpace(objective)
                || objective.Contains('\0'))
                throw new ApiError(422, "invalid_objective");
            Catalog.Secrets.Reject(objective);
        }
        if (writer.Exec(
            """
            UPDATE focus_pins SET focus=$1,objective=$2 WHERE event=$0 AND archived=0
            AND EXISTS(SELECT 1 FROM brain_inbox
                WHERE event=$0 AND state='running' AND run=$3)
            """,
            item.EventId,
            id,
            objective ?? Excerpt(item.Text, 128),
            item.RunId
        ) == 0)
            throw new ApiError(409, "context_changed");
        return true;
    }

    internal (string Id, string Objective) RouteFocus(BrainReceipt item)
    {
        lock (writer.Sync)
            return writer.Rows(
                """
                SELECT focus,coalesce(w.objective,p.objective) FROM focus_pins p
                LEFT JOIN working_memory w ON w.id=p.focus AND w.level!='retired'
                WHERE event=$0
                """,
                r => (r.GetString(0), r.GetString(1)),
                item.EventId
            ).Single();
    }

    private static string Excerpt(string text, int limit) =>
        text.Length <= limit ? text : string.Concat(text.EnumerateRunes().Take(limit)) + "…";

    internal object? Attention(BrainReceipt item, int limit)
    {
        lock (writer.Sync)
            return HasSubject(item.EventId) ? ReadAttention(item, limit) : null;
    }

    private object ReadAttention(BrainReceipt item, int limit)
    {
        (string id, string objective) = RouteFocus(item);
        string cue = limit == 0 ? "" : writer.Scalar(
            "SELECT cue FROM working_memory WHERE id=$0 AND level!='retired'",
            id
        ) as string ?? "";
        IEnumerable<Episode> history = writer.ReadRows(
            """
            SELECT b.event,b.message,b.reply FROM focus_episodes e
            JOIN brain_inbox b ON b.event=e.event
            WHERE e.focus=$0 AND e.detail>0 AND e.archived=0 ORDER BY e.seq DESC LIMIT $1
            """,
            r => new Episode(r.GetString(0), r.GetString(1), r.GetString(2)),
            id,
            limit
        );
        return new { id, objective, cue, turns = RecentTurns(history) };
    }

    private static T[] RecentTurns<T>(IEnumerable<T> history)
    {
        int budget = Math.Min(Capacity.Current.ValueBytes, Capacity.Current.RequestBytes) / 3;
        return history.TakeWhile(
            turn => (budget -= JsonSerializer.SerializeToUtf8Bytes(turn).Length) >= 0
        ).Reverse().ToArray();
    }

    private void RecordEpisode(BrainReceipt item, string reply, bool emergency)
    {
        if (!HasSubject(item.EventId))
            return;
        (string id, string objective) = RouteFocus(item);
        // Allocate in settlement order. Arrival order can differ after a deferral.
        writer.Exec(
            """
            INSERT INTO focus_episodes(event,focus,seq,detail,accessed,archived,processed)
            SELECT event,$1,(SELECT coalesce(max(seq),0)+1 FROM focus_episodes),
                CASE WHEN archived OR evaluated THEN 0 ELSE octet_length(message)
                    +octet_length($2) END,
                $3,archived,evaluated FROM brain_inbox JOIN focus_pins USING(event)
            WHERE event=$0;
            INSERT INTO working_memory
            SELECT focus,$4,1,'detailed',1,accessed,seq,'' FROM focus_episodes
            WHERE event=$0 AND archived=0
            ON CONFLICT(id) DO UPDATE SET revision=revision+1,
                level=CASE WHEN (SELECT processed FROM focus_episodes WHERE event=$0)
                    THEN level ELSE 'detailed' END,
                visits=CASE WHEN level='retired' THEN 1 ELSE visits+1 END,
                last_use=$3,activity=excluded.activity,
                cue=CASE WHEN level='retired' THEN '' ELSE cue END,
                objective=CASE WHEN level='retired' THEN $4 ELSE objective END
            """,
            item.EventId,
            id,
            reply,
            Now(),
            objective
        );
        FitAttention(id, emergency);
    }

    private void FitAttention(string? current, bool emergency = true)
    {
        AttentionLimit limits = LimitsForAttention();
        while (OverCapacity(limits))
        {
            if (!emergency)
                throw new ApiError(409, "attention_capacity");
            string? victim = writer.Scalar(
                """
                SELECT id FROM focus_usage WHERE level!='retired' AND id IS NOT $0
                AND id NOT IN (SELECT focus FROM focus_pins JOIN brain_inbox USING(event)
                    WHERE state='running' AND focus IS NOT NULL)
                ORDER BY activity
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
            VerifyReplacement(id, expected);
            if (!ReduceFocus(id, true))
                throw new ApiError(409, "context_retired");
            VerifyDetailLimit();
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
        writer.Exec(
            """
            UPDATE focus_episodes SET detail=0 WHERE focus=$0
                AND ($1!='reduced' OR seq<(SELECT max(seq) FROM focus_episodes WHERE focus=$0))
            """,
            id,
            next
        );
        StoreRepresentation(id, next, EmergencyCue(id, next));
        return true;
    }

    private void StoreRepresentation(string id, string level, string summary)
    {
        writer.Exec(
            "UPDATE working_memory SET level=$1,cue=$2,revision=revision+1 WHERE id=$0",
            id,
            level,
            summary
        );
        OfferReduction(id);
        CapacityChanged();
        if (level == "retired")
            writer.Exec(
                """
                UPDATE focus_episodes SET archived=1,detail=0 WHERE focus=$0;
                UPDATE followup_subjects SET archived=1 WHERE focus=$0 AND archived=0;
                DELETE FROM focus_routes WHERE focus=$0;
                UPDATE focus_pins SET archived=1,
                    objective=(SELECT objective FROM working_memory WHERE id=$0)
                WHERE focus=$0 AND archived=0 AND event IN (
                    SELECT event FROM brain_inbox LEFT JOIN brain_decisions USING(run)
                    WHERE (state='running' OR
                        (state='deferred' AND brain_decisions.run IS NOT NULL))
                        AND selected_run=run
                );
                DELETE FROM focus_pins WHERE focus=$0 AND archived=0 AND event IN
                    (SELECT event FROM brain_inbox WHERE state IN ('queued','deferred'));
                """,
                id
            );
    }

    // A bounded preview preserves navigation under hard limits without marking evidence read.
    private string EmergencyCue(string id, string level)
    {
        if (level == "retired")
            return "";
        // Prefer an interpreted cue when the current generation already has one.
        if (writer.Scalar(
            """
            SELECT cue FROM working_memory WHERE id=$0 AND EXISTS(
                SELECT 1 FROM focus_episodes WHERE focus=$0 AND processed=1 AND archived=0)
            """,
            id
        ) is string summary)
            return Excerpt(summary, 512);
        List<string> excerpts = writer.Rows(
            """
            SELECT substr(b.message,1,64)||' → '||substr(b.reply,1,96)
            FROM focus_episodes e JOIN brain_inbox b USING(event)
            WHERE focus=$0 AND archived=0 AND detail=0 ORDER BY e.seq DESC LIMIT $1
            """,
            row => row.GetString(0),
            id,
            level == "reduced" ? 4 : 2
        );
        excerpts.Reverse();
        return string.Join("\n", excerpts);
    }
}
