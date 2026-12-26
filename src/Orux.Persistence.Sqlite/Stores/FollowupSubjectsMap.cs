namespace Orux.Persistence.Sqlite;

internal sealed class SqliteFollowupSubjectsMap(SqliteWriteContext db) : FollowupSubjectsMap
{

    internal override List<OriginRow> Origin(string key, string thread) =>
        db.Query<OriginRow>(
            """
            SELECT o.event,s.source,s.focus,s.objective,s.archived FROM followup_subjects s
            JOIN brain_origins o ON o.run=s.source JOIN brain_inbox b USING(event)
            WHERE s.work=@key AND b.thread=@thread
            """,
            new { key, thread });

    internal override int InsertCaptureSubject(string work, string run) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO followup_subjects(work,source,focus,objective,archived)
            SELECT @work,o.run,p.focus,coalesce(w.objective,p.objective),
                coalesce(e.archived,p.archived,0)
            FROM brain_origins o JOIN brain_inbox b USING(event)
            LEFT JOIN focus_episodes e ON e.event=o.event AND b.run=o.run
            LEFT JOIN focus_pins p ON p.event=o.event
                AND (p.selected_run=o.run OR e.focus=p.focus)
            LEFT JOIN working_memory w ON w.id=p.focus AND w.level!='retired'
                AND coalesce(e.archived,p.archived,0)=0
            WHERE o.run=@run
            """,
            new { work, run });
}
