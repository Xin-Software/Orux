using System.Text.Json;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private const string WorkflowPrefix = " workflow ";

    private sealed record Subject(
        string EventId,
        string RunId,
        string? ContextId,
        string? Objective,
        bool Archived
    );

    // Capture the accepted action. A deferred activation can select another subject later.
    private void CaptureSubject(string work, string run) =>
        writer.Exec(
            """
            INSERT OR IGNORE INTO followup_subjects(work,source,focus,objective,archived)
            SELECT $0,o.run,p.focus,coalesce(w.objective,p.objective),
                coalesce(e.archived,p.archived,0)
            FROM brain_origins o JOIN brain_inbox b USING(event)
            LEFT JOIN focus_episodes e ON e.event=o.event AND b.run=o.run
            LEFT JOIN focus_pins p ON p.event=o.event
                AND (p.selected_run=o.run OR e.focus=p.focus)
            LEFT JOIN working_memory w ON w.id=p.focus AND w.level!='retired'
                AND coalesce(e.archived,p.archived,0)=0
            WHERE o.run=$1
            """,
            work,
            run
        );

    private static string? WorkKey(string eventId, string message)
    {
        if (IsReview(eventId))
            return ReviewPrefix + ReviewId(eventId);
        if (!eventId.StartsWith(WorkflowPrefix, StringComparison.Ordinal))
            return null;
        using JsonDocument data = JsonDocument.Parse(message);
        return WorkflowPrefix + data.RootElement.GetProperty("runId").GetString();
    }

    private Subject? Origin(string? key, string thread)
    {
        if (key == null)
            return null;
        return writer.Rows(
            """
            SELECT o.event,s.source,s.focus,s.objective,s.archived FROM followup_subjects s
            JOIN brain_origins o ON o.run=s.source JOIN brain_inbox b USING(event)
            WHERE s.work=$0 AND b.thread=$1
            """,
            row => new Subject(
                row.GetString(0),
                row.GetString(1),
                Text(row, 2),
                Text(row, 3),
                row.GetBoolean(4)
            ),
            key,
            thread
        ).SingleOrDefault();
    }

    // Older databases can reconstruct only subjects that have surviving evidence.
    private void RestoreSubject(string key)
    {
        if (writer.Scalar("SELECT 1 FROM followup_subjects WHERE work=$0", key) != null)
            return;
        string? source = IsReview(key)
            ? writer.Scalar(
                "SELECT source FROM brain_promises WHERE id=$0",
                key[ReviewPrefix.Length..]
            ) as string
            : FindInitiator(key[WorkflowPrefix.Length..])?.RunId;
        if (source != null)
            CaptureSubject(key, source);
    }

    private void PinFollowup(string eventId, string thread, string key)
    {
        RestoreSubject(key);
        Subject? origin = Origin(key, thread);
        writer.Exec(
            """
            INSERT OR REPLACE INTO focus_pins(event,focus,objective) VALUES($0,$1,$2)
            """,
            eventId,
            origin is { Archived: false } ? origin.ContextId : null,
            origin?.Objective
        );
    }

    private bool HasSubject(string eventId) =>
        writer.Scalar("SELECT focus FROM focus_pins WHERE event=$0", eventId) is string;
}
