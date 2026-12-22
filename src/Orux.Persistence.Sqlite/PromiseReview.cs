namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // A queued review can still receive evidence until its first dispatch.
    // Once it starts, finish that report before consuming any new observation.
    private const string ReviewCandidates =
        """
        SELECT p.id,p.thread,json_extract(p.proposal,'$.objective'),
            CASE WHEN e.event IS NOT NULL THEN json_object(
                'eventId',e.event,'runId',e.run,'state',e.state,'message',e.message)
            WHEN r.id IS NOT NULL THEN json_object('runId',r.id,'state',r.state)
            WHEN f.id IS NOT NULL THEN json_object('callId',f.call,'runId',f.child,
                'state',f.state,'exitCode',CASE WHEN f.task_key IS NULL THEN f.exit_code END,
                'reported',json(CASE WHEN f.reported IS NOT NULL THEN 'true' ELSE 'false' END),
                'error',f.error,'commandComparison',f.command_comparison) END,
            p.state IN ('delivered','reviewed') AND p.evaluation IS NULL
                AND json_extract(p.proposal,'$.prediction') IS NOT NULL,
            src.version,json_extract(p.proposal,'$.kind'),o.event
        FROM brain_promises p JOIN runs src ON src.id=p.source
        JOIN brain_origins o ON o.run=p.source
        LEFT JOIN brain_inbox e ON e.event=json_extract(p.proposal,'$.eventId')
            AND e.state='handled'
        LEFT JOIN runs r ON r.id=json_extract(p.proposal,'$.runId')
            AND r.owner='local' AND r.state IN ('completed','failed','cancelled')
        LEFT JOIN action_observations f ON f.id=p.id AND
            (f.state IN ('completed','failed','cancelled','not_admitted'))
        WHERE p.state!='released' AND p.observation IS NULL
        AND (p.state!='queued' OR EXISTS(
            SELECT 1 FROM brain_inbox WHERE event=$1||p.id AND attempts=0
        ))
        AND ((p.state='open' AND json_extract(p.proposal,'$.reviewAt')<=$0)
            OR e.event IS NOT NULL OR r.id IS NOT NULL OR f.id IS NOT NULL)
        ORDER BY p.rowid LIMIT 32
        """;

    // A deadline can prompt a report without proving or disproving the prediction.
    // Keep collecting evidence after delivery, without sending another report.
    private void QueueReviews()
    {
        string now = Now();
        var due = writer.Rows(
            ReviewCandidates,
            row => new
            {
                Id = row.GetString(0),
                Thread = row.GetString(1),
                Objective = row.GetString(2),
                Observation = Text(row, 3),
                Reconsider = row.GetBoolean(4),
                Version = row.GetString(5),
                Kind = Text(row, 6),
                Origin = row.GetString(7),
            },
            now,
            ReviewPrefix
        );
        if (due.Count == 0)
            return;
        writer.Write(
            () =>
            {
                foreach (var item in due)
                {
                    if (item.Observation != null)
                        writer.Exec(
                            "UPDATE brain_promises SET observation=$0,observed=$1 WHERE id=$2",
                            item.Observation,
                            now,
                            item.Id
                        );
                    bool initial = writer.Exec(
                        "UPDATE brain_promises SET state='queued' WHERE id=$0 AND state='open'",
                        item.Id
                    ) == 1;
                    if (!initial && !item.Reconsider)
                        continue;
                    string reference = (initial ? ReviewPrefix : ReconsiderPrefix) + item.Id;
                    writer.Exec(
                        """
                        INSERT INTO brain_inbox(event,thread,message,remember,created)
                        VALUES($0,$1,$2,0,$3)
                        """,
                        reference,
                        item.Thread,
                        item.Objective,
                        now
                    );
                    if (BackgroundExperiment(item.Version, item.Kind))
                        QueueExperiment(item.Origin, reference);
                }
                return due.Count;
            }
        );
    }
}
