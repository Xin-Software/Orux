namespace Orux.Persistence.Sqlite;

[LedgerTable("WorkflowSubscriptions")]
internal sealed partial class SqliteExecutionStore
{
    public List<OutstandingWorkProjection> OutstandingWork(string thread) =>
        db.Query<OutstandingWorkProjection>(
            """
            SELECT r.id,r.state FROM workflow_subscriptions s JOIN runs r ON s.run=r.id
            WHERE s.thread=@thread AND r.state NOT IN ('completed','cancelled','failed')
            ORDER BY r.created DESC LIMIT 8
            """,
            new { thread });

    public object? ReadNotifySubscribers(string run) =>
        db.Scalar(
            """
            SELECT s.run,s.thread FROM workflow_subscriptions s
            JOIN run_tree t ON t.ancestor=s.run WHERE t.child=@run
            """,
            new { run });

    public List<WorkflowSubscriptionsProjection> WorkflowSubscriptions(
        string thread) =>
        db.Query<WorkflowSubscriptionsProjection>(
            """
            SELECT r.id,r.state,i.parent,r.session,r.version
            FROM workflow_subscriptions s JOIN runs r ON r.id=s.run
            JOIN invocations i ON i.child=r.id WHERE s.thread=@thread
            ORDER BY r.created DESC LIMIT 256
            """,
            new { thread });

    public int InsertSubscribeInitiator(string run, string eventId) =>
        db.Execute(
            """
            INSERT INTO workflow_subscriptions(run, thread) SELECT @run,thread FROM brain_inbox
                WHERE event=@eventId
            """,
            new { run, eventId });

    public int InsertSubscribeWorkflow(string run, string thread) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO workflow_subscriptions(run, thread) VALUES(@run,@thread)
            """,
            new { run, thread });
}
