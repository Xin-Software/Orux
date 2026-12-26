namespace Orux.Persistence.Sqlite;

internal sealed class SqliteFocusEpisodesMap(SqliteWriteContext db) : FocusEpisodesMap
{

    internal override List<AccessesRow> Accesses(string id) =>
        db.Query<AccessesRow>(
            """
            SELECT seq,event,accessed FROM focus_episodes
            WHERE focus=@id AND archived=0 ORDER BY seq DESC LIMIT 8
            """,
            new { id });

    internal override List<AttentionCuesRow> AttentionCues(
        string? previous,
        int recentSubjects) =>
        db.Query<AttentionCuesRow>(
            """
            SELECT id,objective,revision, substr(cue,1,128) AS Cue, (SELECT count(*) FROM
                focus_episodes
                    WHERE focus=id AND processed=0 AND archived=0) AS Pending, count(*) OVER
                () AS Count, sum(size) OVER () AS Bytes FROM focus_usage WHERE level!='retired'
            ORDER BY id IS @previous DESC,activity DESC,id LIMIT @recentSubjects
            """,
            new { previous, recentSubjects });

    internal override List<ContextHistoryRow> ContextHistory(
        string id,
        long after,
        bool archive,
        bool pendingOnly) =>
        db.Query<ContextHistoryRow>(
            """
            SELECT e.seq,e.event,b.message,b.reply,e.processed,e.archived,b.run
            FROM focus_episodes e JOIN brain_inbox b USING(event)
            WHERE e.focus=@id AND e.seq>@after AND (@archive OR e.archived=0)
                AND (NOT @pendingOnly OR e.processed=0) ORDER BY e.seq LIMIT 33
            """,
            new { id, after, archive, pendingOnly });

    internal override List<string> EmergencyCue(string id, int pageLimit) =>
        db.Query<string>(
            """
            SELECT substr(b.message,1,64)||' → '||substr(b.reply,1,96)
            FROM focus_episodes e JOIN brain_inbox b USING(event)
            WHERE focus=@id AND archived=0 AND detail=0 ORDER BY e.seq DESC LIMIT @pageLimit
            """,
            new { id, pageLimit });

    internal override List<ExperiencesRow> Experiences(string id) =>
        db.Query<ExperiencesRow>(
            """
            SELECT e.event,e.focus,i.run,i.created, CASE WHEN length(i.message)<=1024 THEN
                i.message
                    ELSE substr(i.message,1,512)||'…'||substr(i.message,-512) END
                ||' → '||
                CASE WHEN length(i.reply)<=1024 THEN i.reply
                    ELSE substr(i.reply,1,512)||'…'||substr(i.reply,-512) END AS Excerpt,
                json_extract(p.proposal,'$.prediction') AS Prediction,p.evaluation,
                substr(p.observation,1,256) AS Observation, json_extract(p.proposal,'$.confidence')
                AS Confidence, json_extract(p.proposal,'$.desiredOutcome') AS DesiredOutcome FROM
                focus_episodes e JOIN brain_inbox i USING(event)
            LEFT JOIN brain_promises p ON p.id=e.event AND EXISTS(
                SELECT 1 FROM brain_origins WHERE run=p.source AND event=e.event)
            WHERE e.event IN (SELECT value FROM brain_beliefs b,json_each(b.events)
                WHERE b.event=@id) ORDER BY e.seq
            """,
            new { id });

    internal override long? HasEvent(string eventId) =>
        db.Scalar<long?>("SELECT 1 FROM focus_episodes WHERE event=@eventId", new { eventId });

    internal override IEnumerable<AttentionRow> ReadAttention(string id, int limit) =>
        db.Stream<AttentionRow>(
            """
            SELECT b.event,b.message,b.reply FROM focus_episodes e
            JOIN brain_inbox b ON b.event=e.event
            WHERE e.focus=@id AND e.detail>0 AND e.archived=0 ORDER BY e.seq DESC LIMIT @limit
            """,
            new { id, limit });

    internal override object? ReadConsolidate(string events) =>
        db.Scalar(
            """
            SELECT count(*) FROM focus_episodes WHERE event IN
                (SELECT value FROM json_each(@events))
            """,
            new { events });

    internal override object? ReadDiscoverySources(string events) =>
        db.Scalar(
            """
            SELECT count(*) FROM focus_episodes JOIN brain_inbox USING(event)
            WHERE state='handled' AND instr(event,' ')=0
                AND event IN (SELECT value FROM json_each(@events))
            """,
            new { events });

    internal override object? ReadOfferReduction(string id) =>
        db.Scalar(
            """
            SELECT event FROM focus_episodes WHERE focus=@id AND archived=0
                AND processed=0 AND instr(event,' ')=0 ORDER BY seq DESC LIMIT 1
            """,
            new { id });

    internal override object? ReadPreviousSubject(string thread) =>
        db.Scalar(
            """
            SELECT e.focus FROM focus_episodes e JOIN brain_inbox b USING(event)
            WHERE b.thread=@thread AND e.archived=0 AND b.state='handled'
                AND instr(b.event,' ')=0
            ORDER BY e.seq DESC LIMIT 1
            """,
            new { thread });

    internal override object? ReadRetainedRun(string id) =>
        db.Scalar(
            """
            SELECT b.run FROM focus_episodes JOIN brain_inbox b USING(event)
            WHERE event=@id AND instr(event,' ')=0 AND b.state='handled'
            """,
            new { id });

    internal override List<RelatedEpisodesRow> RelatedEpisodes(
        string events,
        string topic,
        int limit) =>
        db.Query<RelatedEpisodesRow>(
            """
            WITH recent AS (
                SELECT event FROM focus_episodes ORDER BY rowid DESC LIMIT 128
            ), matches AS (
                SELECT e.event,e.focus,b.run,b.message,b.reply,e.seq
                FROM focus_episodes e JOIN brain_inbox b USING(event)
                WHERE b.state='handled' AND instr(b.event,' ')=0 AND
                    (e.event IN (SELECT value FROM json_each(@events)) OR
                     (e.event IN recent AND instr(lower(b.message),lower(@topic))>0))
            )
            SELECT event,focus,run, substr(message,1,384) AS Message, substr(reply,1,256) AS
                Reply , length(message)>384 OR length(reply)>256 AS Truncated FROM matches
            ORDER BY seq DESC LIMIT @limit
            """,
            new { events, topic, limit });

    internal override List<string> ReplaceFocus(string id) =>
        db.Query<string>(
            """
            SELECT event FROM focus_episodes WHERE focus=@id AND processed=0 AND archived=0
            ORDER BY seq LIMIT 33
            """,
            new { id });

    internal override List<SourceEdgesRow> SourceEdges(string eventId) =>
        db.Query<SourceEdgesRow>(
            """
            SELECT 'inSubject' AS Kind, 'subject:'||focus AS Target FROM focus_episodes WHERE
                event=@eventId AND archived=0
            UNION ALL SELECT 'partOf','task:'||task FROM task_events WHERE event=@eventId
            UNION ALL SELECT 'committed','promise:'||p.id FROM brain_origins o
                JOIN brain_promises p ON p.source=o.run WHERE o.event=@eventId AND
                p.state!='released'
            UNION ALL SELECT 'originOf','work:'||f.work FROM brain_origins o
            JOIN followup_subjects f ON f.source=o.run WHERE o.event=@eventId AND f.archived=0
            LIMIT 8
            """,
            new { eventId });

    internal override List<WorkingContextsRow> WorkingContexts(
        long limit,
        long offset,
        string? previous) =>
        db.Query<WorkingContextsRow>(
            """
            SELECT id,objective,revision,level,size,cue,visits, last_use AS LastUse, (SELECT
                coalesce(max(seq),0) FROM focus_episodes)-activity AS Intervening, (SELECT
                count(*) FROM focus_episodes
                    WHERE focus=id AND processed=0 AND archived=0) AS Pending FROM focus_usage
                WHERE level!='retired' ORDER BY id IS @previous DESC,activity DESC,id
            LIMIT @limit OFFSET @offset
            """,
            new { limit, offset, previous });

    internal override int InsertRecordEpisode(
        string eventId,
        string focus,
        string reply,
        string lastUse,
        string objective) =>
        db.Execute(
            """
            INSERT INTO focus_episodes(event,focus,seq,detail,accessed,archived,processed)
            SELECT event,@focus,(SELECT coalesce(max(seq),0)+1 FROM focus_episodes),
                CASE WHEN archived OR evaluated THEN 0 ELSE octet_length(message)
                    +octet_length(@reply) END,
                @lastUse,archived,evaluated FROM brain_inbox JOIN focus_pins USING(event)
            WHERE event=@eventId;
            INSERT INTO working_memory(id, objective, revision, level, visits, last_use,
                activity, cue) SELECT focus,@objective,1,'detailed',1,accessed,seq,'' FROM
                focus_episodes
            WHERE event=@eventId AND archived=0
            ON CONFLICT(id) DO UPDATE SET revision=revision+1,
                level=CASE WHEN (SELECT processed FROM focus_episodes WHERE event=@eventId)
                    THEN level ELSE 'detailed' END,
                visits=CASE WHEN level='retired' THEN 1 ELSE visits+1 END,
                last_use=@lastUse,activity=excluded.activity,
                cue=CASE WHEN level='retired' THEN '' ELSE cue END,
                objective=CASE WHEN level='retired' THEN @objective ELSE objective END
            """,
            new { eventId, focus, reply, lastUse, objective });

    internal override int UpdateReduceFocus(string id, string next) =>
        db.Execute(
            """
            UPDATE focus_episodes SET detail=0 WHERE focus=@id
            AND (@next!='reduced' OR seq<(SELECT max(seq) FROM focus_episodes WHERE focus=@id))
            """,
            new { id, next });

    internal override int UpdateReplaceFocus(string id, string events, string level) =>
        db.Execute(
            """
            UPDATE focus_episodes SET processed=1 WHERE focus=@id
                AND event IN (SELECT value FROM json_each(@events));
            UPDATE focus_episodes SET detail=0 WHERE focus=@id AND processed=1
                AND (@level!='reduced' OR seq<(SELECT max(seq) FROM focus_episodes WHERE
                focus=@id));
            """,
            new { id, events, level });

    internal override int UpdateStoreRepresentation(string id) =>
        db.Execute(
            """
            UPDATE focus_episodes SET archived=1,detail=0 WHERE focus=@id;
            UPDATE followup_subjects SET archived=1 WHERE focus=@id AND archived=0;
            DELETE FROM focus_routes WHERE focus=@id;
            UPDATE focus_pins SET archived=1,
                objective=(SELECT objective FROM working_memory WHERE id=@id)
            WHERE focus=@id AND archived=0 AND event IN (
                SELECT brain_inbox.event FROM brain_inbox LEFT JOIN brain_origins USING(run)
                WHERE (state='running' OR
                    (state='deferred' AND brain_origins.decision IS NOT NULL))
                    AND selected_run=run
            );
            DELETE FROM focus_pins WHERE focus=@id AND archived=0 AND event IN
                (SELECT event FROM brain_inbox WHERE state IN ('queued','deferred'));
            """,
            new { id });
}
