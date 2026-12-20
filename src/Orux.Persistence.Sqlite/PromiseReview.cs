namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // A deadline can prompt a report without proving or disproving the prediction.
    // Keep collecting evidence after delivery, without sending another report.
    private void QueueReviews()
    {
        string now = Now();
        var due = writer.Rows(
            """
            SELECT p.id,p.thread,json_extract(p.proposal,'$.objective'),
                CASE WHEN e.event IS NOT NULL THEN json_object(
                    'eventId',e.event,'runId',e.run,'state',e.state,'message',e.message)
                WHEN r.id IS NOT NULL THEN json_object('runId',r.id,'state',r.state) END
            FROM brain_promises p
            LEFT JOIN brain_inbox e ON e.event=json_extract(p.proposal,'$.eventId')
                AND e.state='handled'
            LEFT JOIN runs r ON r.id=json_extract(p.proposal,'$.runId')
                AND r.owner='local' AND r.state IN ('completed','failed','cancelled')
            WHERE p.state!='released' AND p.observation IS NULL
            AND ((p.state='open' AND json_extract(p.proposal,'$.reviewAt')<=$0)
                OR e.event IS NOT NULL OR r.id IS NOT NULL)
            ORDER BY p.rowid LIMIT 32
            """,
            row => new
            {
                Id = row.GetString(0),
                Thread = row.GetString(1),
                Objective = row.GetString(2),
                Observation = Text(row, 3),
            },
            now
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
                    if (writer.Exec(
                        "UPDATE brain_promises SET state='queued' WHERE id=$0 AND state='open'",
                        item.Id
                    ) == 1)
                        writer.Exec(
                            """
                            INSERT INTO brain_inbox(event,thread,message,remember,created)
                            VALUES($0,$1,$2,0,$3)
                            """,
                            ReviewPrefix + item.Id,
                            item.Thread,
                            item.Objective,
                            now
                        );
                }
                return due.Count;
            }
        );
    }
}
