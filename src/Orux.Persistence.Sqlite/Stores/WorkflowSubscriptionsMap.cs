namespace Orux.Persistence.Sqlite;

internal sealed class WorkflowSubscriptionsMap(SqliteWriteContext db)
{
    internal sealed class OutstandingWorkRow
    {
        internal string Id { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal sealed class WorkflowSubscriptionsRow
    {
        internal string Id { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal string Parent { get; init; } = null!;
        internal string Session { get; init; } = null!;
        internal string Version { get; init; } = null!;
    }

    internal List<OutstandingWorkRow> OutstandingWork(string thread) =>
        db.Query<OutstandingWorkRow>(
            """
            SELECT r.id,r.state FROM workflow_subscriptions s JOIN runs r ON s.run=r.id
            WHERE s.thread=@thread AND r.state NOT IN ('completed','cancelled','failed')
            ORDER BY r.created DESC LIMIT 8
            """,
            new { thread });

    internal object? ReadNotifySubscribers(string run) =>
        db.Scalar(
            """
            SELECT s.run,s.thread FROM workflow_subscriptions s
            JOIN run_tree t ON t.ancestor=s.run WHERE t.child=@run
            """,
            new { run });

    internal List<WorkflowSubscriptionsRow> WorkflowSubscriptions(
        string thread) =>
        db.Query<WorkflowSubscriptionsRow>(
            """
            SELECT r.id,r.state,i.parent,r.session,r.version
            FROM workflow_subscriptions s JOIN runs r ON r.id=s.run
            JOIN invocations i ON i.child=r.id WHERE s.thread=@thread
            ORDER BY r.created DESC LIMIT 256
            """,
            new { thread });

    internal int InsertSubscribeInitiator(string run, string eventId) =>
        db.Execute(
            """
            INSERT INTO workflow_subscriptions(run, thread) SELECT @run,thread FROM brain_inbox
                WHERE event=@eventId
            """,
            new { run, eventId });

    internal int InsertSubscribeWorkflow(string run, string thread) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO workflow_subscriptions(run, thread) VALUES(@run,@thread)
            """,
            new { run, thread });
}
