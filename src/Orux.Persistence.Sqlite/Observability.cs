namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    /// <summary>Records an activity lifecycle event and its execution charges.</summary>
    public void RecordActivity(
        string run,
        string activity,
        string occurrence,
        string type,
        double? durationMs = null,
        string? ownerOccurrence = null,
        string? ownerActivity = null,
        string? phase = null,
        bool authored = true,
        string? title = null
    ) => writer.Write(
        () =>
    {
        if (type == "activity.started")
            ChargeActivation(run);
        string status = ActivityStatus(type);
        string now = Now();
        if (authored && ownerOccurrence == null)
        {
            writer.Exec(
                """
                INSERT INTO activity_occurrences(
                    run,visit,block,number,started,updated,status,completed,duration,
                    activations,title
                )
                SELECT $0,$1,$2,COUNT(*)+1,$3,$3,$4,$5,$6,$7,$8
                FROM activity_occurrences WHERE run=$0 AND block=$2
                ON CONFLICT(visit) DO UPDATE SET status=excluded.status,updated=excluded.updated,
                    title=COALESCE(excluded.title,activity_occurrences.title),
                    completed=excluded.completed,
                    duration=activity_occurrences.duration+excluded.duration,
                    activations=activity_occurrences.activations+excluded.activations
                """,
                run,
                occurrence,
                activity,
                now,
                status,
                status is "running" or "suspended" ? null : now,
                durationMs ?? 0,
                type == "activity.started" ? 1 : 0,
                title
            );
        }
        else if (ownerOccurrence != null && ownerActivity != null &&
            phase is "dispatch" or "background" or "delivery")
        {
            writer.Exec(
                """
                UPDATE activity_occurrences SET updated=$2,phases=json_set(phases,$3,json($4))
                WHERE run=$0 AND visit=$1
                """,
                run,
                ownerOccurrence,
                now,
                "$." + phase,
                System.Text.Json.JsonSerializer.Serialize(
                    new { status, observedAt = now, durationMs }
                )
            );
        }
        writer.Changed(run);
        return 0;
    }
    );

    private static string ActivityStatus(string type) =>
        type switch
        {
            "activity.started" => "running",
            "activity.failed" => "faulted",
            "activity.cancelled" => "cancelled",
            "activity.waiting" => "suspended",
            _ => "completed"
        };

    private void ChargeActivation(string run)
    {
        if (TreeActivityCharges(run) >= Limits.Activities)
            throw new InvalidOperationException("activity_limit");
        writer.Exec(
            "INSERT INTO activity_charges VALUES($0,1) " +
            "ON CONFLICT(run) DO UPDATE SET activations=activations+1",
            run
        );
    }
}
