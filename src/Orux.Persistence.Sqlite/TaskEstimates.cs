using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // Membership applies to the whole stimulus, including work before the first estimate.
    // Only one objective owns its cost. A conversation and a subject may span many tasks.
    private void InitializeTasks() => writer.Exec(
        """
        CREATE TABLE IF NOT EXISTS task_events(
            event TEXT PRIMARY KEY REFERENCES brain_inbox(event),task TEXT NOT NULL);
        CREATE INDEX IF NOT EXISTS task_members ON task_events(task);
        CREATE TABLE IF NOT EXISTS task_updates(
            seq INTEGER PRIMARY KEY,task TEXT NOT NULL,event TEXT NOT NULL,
            run TEXT NOT NULL,record TEXT NOT NULL,created INTEGER NOT NULL,
            UNIQUE(run,record));
        CREATE INDEX IF NOT EXISTS task_history ON task_updates(task,seq);
        """
    );

    internal object BrainTask(BrainReceipt item, JsonObject request)
    {
        if (!IsOperatorEvent(item.EventId))
            throw new ApiError(403, "operator_required");
        return writer.Write<object>(
            () =>
            {
                if (!CanCompareEffort(item))
                    throw new ApiError(409, "brain_changed");
                string? id = (string?)request["id"];
                if (id == null)
                {
                    if (request.Any(field => field.Key != "search"))
                        throw new ApiError(422, "task_id_required");
                    return SearchTasks(item, (string?)request["search"] ?? "");
                }
                string task = Fields.Key(id);
                if (request.Count > 1)
                    TrackTask(item, task, request);
                return TaskSamples("", task);
            }
        );
    }

    private void TrackTask(BrainReceipt item, string task, JsonObject request)
    {
        string text = request.ToJsonString();
        Catalog.Secrets.Reject(text);
        if (request["search"] != null || text.Length > 1536
            || (string?)request["state"] is not ("open" or "completed" or "abandoned"))
            throw new ApiError(422, "invalid_task");
        if ((long?)request["tokens"] is < 0 || (long?)request["elapsedMinutes"] is < 0)
            throw new ApiError(422, "invalid_task");
        string? objective = writer.Scalar(
            """
            SELECT json_extract(record,'$.objective') FROM task_updates
            WHERE task=$0 ORDER BY seq LIMIT 1
            """,
            task
        ) as string;
        string? proposed = (string?)request["objective"];
        if (objective == null && string.IsNullOrWhiteSpace(proposed))
            throw new ApiError(422, "objective_required");
        if (objective != null && proposed != null && proposed != objective)
            throw new ApiError(409, "objective_conflict");
        writer.Exec(
            "INSERT OR IGNORE INTO task_events(event,task) VALUES($0,$1)",
            item.EventId,
            task
        );
        if ((string?)writer.Scalar(
            "SELECT task FROM task_events WHERE event=$0",
            item.EventId
        ) != task)
            throw new ApiError(409, "task_conflict");
        writer.Exec(
            """
            INSERT OR IGNORE INTO task_updates(task,event,run,record,created)
            VALUES($0,$1,$2,$3,unixepoch())
            """,
            task,
            item.EventId,
            item.RunId,
            text
        );
    }

    private object[] TaskSamples(string query, string? task) => writer.Rows(
        """
        WITH first AS (
            SELECT task,min(seq) AS start,max(seq) AS latest FROM task_updates
            WHERE $0 IS NULL OR task=$0 GROUP BY task
        )
        SELECT f.task,json_extract(a.record,'$.objective') AS objective,
            json_extract(b.record,'$.state'),b.seq FROM first f
        JOIN task_updates a ON a.seq=f.start JOIN task_updates b ON b.seq=f.latest
        WHERE instr(lower(objective),lower($1))>0 ORDER BY b.seq DESC LIMIT 4
        """,
        r => (Id: r.GetString(0), Objective: r.GetString(1), State: r.GetString(2)),
        task,
        query
    ).Select(
        t => new
        {
            t.Id,
            t.Objective,
            t.State,
            estimates = writer.Rows(
                """
                WITH estimates AS (
                    SELECT seq,created,record FROM task_updates WHERE task=$0 AND
                    (json_extract(record,'$.tokens') IS NOT NULL
                    OR json_extract(record,'$.elapsedMinutes') IS NOT NULL)
                )
                SELECT seq,created,record FROM estimates
                WHERE seq=(SELECT min(seq) FROM estimates)
                    OR seq IN (SELECT seq FROM estimates ORDER BY seq DESC LIMIT 3)
                ORDER BY seq DESC
                """,
                r => new
                {
                    revision = r.GetInt64(0),
                    at = r.GetInt64(1),
                    estimate = JsonNode.Parse(r.GetString(2)),
                },
                t.Id
            ),
            effort = ExperienceEffort(null, t.Id),
        }
    ).ToArray();
}
