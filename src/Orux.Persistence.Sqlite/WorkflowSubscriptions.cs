using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    internal object SubscribeWorkflow(string run, string? thread)
    {
        return writer.Write(
            () =>
            {
                RequireBrain();
                Get("local", run);
                if (writer.Scalar(
                    "SELECT 1 FROM invocations WHERE root=child AND child=$0",
                    run
                ) == null)
                    throw new ApiError(422, "not_delegated");
                if (thread != null)
                    writer.Exec(
                        "INSERT OR IGNORE INTO workflow_subscriptions VALUES($0,$1)",
                        run,
                        thread
                    );
                NotifySubscribers(run);
                return new { runId = run, conversationId = thread };
            }
        );
    }

    internal object WorkflowSubscriptions(string thread)
    {
        lock (writer.Sync)
            return writer.Rows(
                """
                SELECT r.id,r.state,i.parent,r.session,r.version
                FROM workflow_subscriptions s JOIN runs r ON r.id=s.run
                JOIN invocations i ON i.child=r.id WHERE s.thread=$0
                ORDER BY r.created DESC LIMIT 256
                """,
                r => new
                {
                    runId = r.GetString(0),
                    state = r.GetString(1),
                    parent = r.GetString(2),
                    sessionId = r.GetString(3),
                    version = r.GetString(4)
                },
                thread
            );
    }

    private object OutstandingWork(string thread) => new
    {
        promises = writer.Rows(
            """
            SELECT id,json_extract(proposal,'$.objective'),json_extract(proposal,'$.reviewAt')
            FROM brain_promises WHERE thread=$0 AND state IN ('open','queued')
            ORDER BY json_extract(proposal,'$.reviewAt'),rowid LIMIT 8
            """,
            row => new
            {
                id = row.GetString(0),
                objective = row.GetString(1),
                reviewAt = row.GetString(2),
            },
            thread
        ),
        delegated = writer.Rows(
            """
            SELECT r.id,r.state FROM workflow_subscriptions s JOIN runs r ON s.run=r.id
            WHERE s.thread=$0 AND r.state NOT IN ('completed','cancelled','failed')
            ORDER BY r.created DESC LIMIT 8
            """,
            row => new { runId = row.GetString(0), state = row.GetString(1) },
            thread
        ),
    };

    private string? BrainOrigin(string run) =>
        writer.Scalar(
            """
            SELECT event FROM brain_origins JOIN run_lineage ON ancestor=run WHERE child=$0
            """,
            run
        ) as string;

    private void SubscribeInitiator(string parent, string child)
    {
        if (BrainOrigin(parent) is not string source)
            return;
        if (!IsOperatorEvent(source))
            throw new InvalidOperationException("operator_request_required");
        writer.Exec(
            """
            INSERT INTO workflow_subscriptions SELECT $0,thread FROM brain_inbox WHERE event=$1
            """,
            child,
            source
        );
    }

    // Both local state changes and routing retries use authoritative run and interaction records.
    private void NotifySubscribers(string run)
    {
        const string subscriptions = """
            SELECT s.run,s.thread FROM workflow_subscriptions s
            JOIN run_tree t ON t.ancestor=s.run WHERE t.child=$0
            """;
        if (writer.Scalar(subscriptions, run) == null)
            return;
        int queued = writer.Exec(
            $$"""
            WITH subscribers AS ({{subscriptions}}),
            events(id,run,state,question) AS (
                SELECT id||' '||state,id,state,NULL FROM runs
                WHERE id IN (SELECT run FROM subscribers) AND state IN ({{Terminal}})
                UNION ALL
                SELECT q.id,t.ancestor,'input',q.id FROM block_questions q
                JOIN run_tree t ON t.child=q.run WHERE q.state='pending'
                    AND t.ancestor IN (SELECT run FROM subscribers)
            )
            INSERT OR IGNORE INTO brain_inbox(event,thread,message,remember,created)
            SELECT ' workflow '||e.id||' '||s.thread,s.thread,
                json_object('runId',e.run,'state',e.state,'interactionId',e.question),
                0,$1 FROM events e JOIN subscribers s ON s.run=e.run
            """,
            run,
            Now()
        );
        if (queued > 0)
            writer.AfterCommit(Wake);
    }
}
