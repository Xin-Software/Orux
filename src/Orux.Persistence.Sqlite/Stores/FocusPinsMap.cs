namespace Orux.Persistence.Sqlite;

internal sealed class SqliteFocusPinsMap(SqliteWriteContext db) : FocusPinsMap
{

    public override object? GetFocusByEvent(string eventId) =>
        db.Scalar("SELECT focus FROM focus_pins WHERE event=@eventId", new { eventId });

    public override object? GetObjectiveByEvent(string eventId) =>
        db.Scalar("SELECT objective FROM focus_pins WHERE event=@eventId", new { eventId });

    public override long? HasEvent(string eventId) =>
        db.Scalar<long?>("SELECT 1 FROM focus_pins WHERE event=@eventId", new { eventId });

    public override object? ReadFitAttention(string? current) =>
        db.Scalar(
            """
            SELECT id FROM focus_usage WHERE level!='retired' AND id IS NOT @current
            AND id NOT IN (SELECT focus FROM focus_pins JOIN brain_inbox USING(event)
                WHERE state='running' AND focus IS NOT NULL)
            ORDER BY activity
            LIMIT 1
            """,
            new { current });

    public override long? ReadHasExplicitRoute(string eventId) =>
        db.Scalar<long?>(
            "SELECT 1 FROM focus_pins WHERE event=@eventId AND routed=1", new { eventId });

    public override long? ReadRetainEpisode(string eventId, string runId) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM focus_pins WHERE event=@eventId AND selected_run=@runId
            """,
            new { eventId, runId });

    public override object? ReadRoute(string eventId) =>
        db.Scalar(
            "SELECT focus FROM focus_pins WHERE event=@eventId AND routed=1",
            new { eventId });

    public override long? ReadSelectedSubject(string eventId, string id, string? runId) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM focus_pins JOIN brain_inbox USING(event)
            WHERE event=@eventId AND focus=@id AND selected_run=run AND run=@runId AND
                state='running'
                AND archived=0 AND evaluated=0
            """,
            new { eventId, id, runId });

    public override long? ReadVerifyReplacement(string id, string? activeEvent) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM focus_pins JOIN brain_inbox USING(event)
            WHERE focus=@id AND state='running' AND event IS NOT @activeEvent
            """,
            new { id, activeEvent });

    public override List<RouteFocusRow> RouteFocus(string eventId) =>
        db.Query<RouteFocusRow>(
            """
            SELECT focus, coalesce(w.objective,p.objective) AS Objective FROM focus_pins p
            LEFT JOIN working_memory w ON w.id=p.focus AND w.level!='retired'
            WHERE event=@eventId
            """,
            new { eventId });

    public override int InsertPinFocus(string eventArg, string objective, string fallback) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO focus_pins(event,focus,objective,routed)
            SELECT @eventArg,coalesce(focus,@objective),coalesce(r.objective,@fallback),r.focus
                IS NOT NULL
            FROM (SELECT 1) LEFT JOIN focus_routes r ON thread=@objective
            """,
            new { eventArg, objective, fallback });

    public override int InsertPinFollowup(string eventArg, string? focus, string? objective) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO focus_pins(event,focus,objective) VALUES(@eventArg,@focus,
                @objective)
            """,
            new { eventArg, focus, objective });

    public override int UpdateAttend(string? selectedRun, string eventId) =>
        db.Execute(
            """
            UPDATE focus_pins SET selected_run=@selectedRun WHERE event=@eventId AND archived=0
            """,
            new { selectedRun, eventId });

    public override int UpdateCheckpointExperience(string eventId) =>
        db.Execute("UPDATE focus_pins SET evaluated=1 WHERE event=@eventId", new { eventId });

    public override int UpdatePinSelection(
        string eventId,
        string id,
        string objective,
        string? runId) =>
        db.Execute(
            """
            UPDATE focus_pins SET focus=@id,objective=@objective WHERE event=@eventId AND
                archived=0
            AND EXISTS(SELECT 1 FROM brain_inbox
                WHERE event=@eventId AND state='running' AND run=@runId)
            """,
            new { eventId, id, objective, runId });

    public override int UpdateRecallStimulus(string? selectedRun, string eventId) =>
        db.Execute(
            """
            UPDATE focus_pins SET selected_run=@selectedRun WHERE event=@eventId
            """,
            new { selectedRun, eventId });
}
