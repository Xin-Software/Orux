namespace Orux.Persistence.Sqlite;

internal sealed class InvocationsMap(SqliteWriteContext db)
{
    internal sealed class CancelVisitRow
    {
        internal string Child { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal sealed class InvocationsPageRow
    {
        internal string? Result { get; init; }
        internal string? Outcome { get; init; }
        internal string? Operation { get; init; }
        internal string Parent { get; init; } = null!;
        internal string Root { get; init; } = null!;
        internal string Child { get; init; } = null!;
        internal string Visit { get; init; } = null!;
        internal string CallKey { get; init; } = null!;
        internal string Binding { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal bool InvalidOutput { get; init; }
    }

    internal sealed class InvocationPolicyCurrentRow
    {
        internal string Binding { get; init; } = null!;
        internal string Contract { get; init; } = null!;
        internal string Owner { get; init; } = null!;
        internal string Parent { get; init; } = null!;
    }

    internal sealed class TraceParentRow
    {
        internal string? TraceSpan { get; init; }
        internal string Root { get; init; } = null!;
        internal string Parent { get; init; } = null!;
        internal string Visit { get; init; } = null!;
        internal int Depth { get; init; }
    }

    internal sealed class ObjectiveProgressRow
    {
        internal string Id { get; init; } = null!;
        internal string Workflow { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal sealed class TaskStatusRow
    {
        internal string? Session { get; init; }
        internal string? Outcome { get; init; }
        internal string? Interaction { get; init; }
        internal string? Focus { get; init; }
        internal string? Input { get; init; }
        internal string? ParentSession { get; init; }
        internal string Id { get; init; } = null!;
        internal string Workflow { get; init; } = null!;
        internal string Version { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal string Thread { get; init; } = null!;
        internal string Event { get; init; } = null!;
        internal string Parent { get; init; } = null!;
        internal string CallKey { get; init; } = null!;
    }

    internal sealed class TaskInteractionsRow
    {
        internal string? Title { get; init; }
        internal string? Description { get; init; }
        internal string Id { get; init; } = null!;
        internal string Question { get; init; } = null!;
        internal string Kind { get; init; } = null!;
        internal string Thread { get; init; } = null!;
    }

    internal sealed class CancelChildrenRow
    {
        internal string Child { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal List<CancelChildrenRow> CancelChildren(string id) =>
        db.Query<CancelChildrenRow>(
            """
            SELECT child,state FROM invocations JOIN runs ON child=id WHERE parent=@id AND
                child<>root AND state IN ('running','queued','resuming','suspended')
            """,
            new { id });

    internal List<CancelVisitRow> CancelVisit(string run, string visit) =>
        db.Query<CancelVisitRow>(
            """
            SELECT child,state FROM invocations JOIN runs ON id=child WHERE parent=@run AND
                visit=@visit AND child<>root AND state IN ('queued','running','resuming',
                'suspended')
            """,
            new { run, visit });

    internal List<long> ChildInvocations(string parent, long cursor, int pageLimit) =>
        db.Query<long>(
            """
            SELECT coalesce(octet_length(result),0) FROM invocations JOIN runs ON id=child
            WHERE parent=@parent AND invocations.rowid>@cursor ORDER BY invocations.rowid LIMIT
                @pageLimit
            """,
            new { parent, cursor, pageLimit });

    internal List<string> ChildProjectionChanged(string run) =>
        db.Query<string>("SELECT parent FROM invocations WHERE child=@run", new { run });

    internal List<string> DescendantProjectionChanged(string run) =>
        db.Query<string>("SELECT ancestor FROM run_lineage WHERE child=@run", new { run });

    internal object? GetBindingByChild(string run) =>
        db.Scalar("SELECT binding FROM invocations WHERE child=@run", new { run });

    internal object? GetDepthByChild(string parent) =>
        db.Scalar("SELECT depth FROM invocations WHERE child=@parent", new { parent });

    internal object? GetRootByChild(string parent) =>
        db.Scalar("SELECT root FROM invocations WHERE child=@parent", new { parent });

    internal long? HasChild(string run) =>
        db.Scalar<long?>("SELECT 1 FROM invocations WHERE child=@run", new { run });

    internal long? HasParent(string parent) =>
        db.Scalar<long?>("SELECT 1 FROM invocations WHERE parent=@parent", new { parent });

    internal List<InvocationPolicyCurrentRow> InvocationPolicyCurrent(string run) =>
        db.Query<InvocationPolicyCurrentRow>(
            """
            SELECT binding,contract,owner,parent FROM run_lineage JOIN invocations ON
                invocations.child=ancestor JOIN runs ON runs.id=ancestor WHERE
                run_lineage.child=@run
            """,
            new { run });

    internal List<ObjectiveProgressRow> ObjectiveProgress(string run) =>
        db.Query<ObjectiveProgressRow>(
            """
            SELECT r.id,r.workflow,r.state FROM invocations i
            JOIN runs r ON r.id=i.child WHERE i.parent=@run
            ORDER BY r.created DESC LIMIT 8
            """,
            new { run });

    internal List<string> OutstandingDelegates(string root) =>
        db.Query<string>(
            """
            SELECT child FROM invocations JOIN runs ON id=child WHERE root=@root AND consumed=0
                AND session IS NOT NULL AND state IN
                ('suspended','resuming','running','cancelling')
            """,
            new { root });

    internal long? ReadAmbiguousEffects(string run) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM run_tree JOIN runs ON id=child WHERE ancestor=@run AND child!=@run
                AND state IN ('uncertain','interrupted')
            """,
            new { run });

    internal long? ReadApprovedTaskSession(string run, string session) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations i JOIN runs r ON i.child=r.id
            WHERE i.root=i.child AND i.visit='command' AND i.child=@run AND r.session=@session
            """,
            new { run, session });

    internal long? ReadAwaitAllowance(string runId) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM run_lineage l JOIN runs r ON r.id=l.child
            WHERE l.ancestor=@runId AND r.run_reason='weekly_budget_exhausted'
            """,
            new { runId });

    internal object? ReadBudgetRoot(string run) =>
        db.Scalar(
            """
            WITH RECURSIVE chain(id) AS (
                SELECT @run UNION ALL SELECT parent FROM invocations JOIN chain ON child=id
            )
            SELECT id FROM chain WHERE NOT EXISTS(SELECT 1 FROM invocations WHERE child=id)
            """,
            new { run });

    internal object? ReadCapacityWait(string root) =>
        db.Scalar(
            """
            SELECT r.run_reason FROM run_lineage l JOIN runs r ON r.id=l.child
            WHERE l.ancestor=@root AND r.run_reason IN ('discovery_request_limit',
                'weekly_budget_exhausted')
            ORDER BY r.run_reason DESC LIMIT 1
            """,
            new { root });

    internal long? ReadCheckCallLimits(string parent) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM run_tree JOIN runs ON id=ancestor WHERE child=@parent AND state IN
                ('completed','failed','cancelled','interrupted','uncertain','cancelling')
            """,
            new { parent });

    internal object? CountActiveDescendants(string root) =>
        db.Scalar(
            """
            SELECT count(*) FROM invocations JOIN runs ON child=id WHERE parent IN (SELECT
                child FROM run_lineage WHERE ancestor=@root) AND state NOT IN ('completed',
                'failed','cancelled','interrupted','uncertain')
            """,
            new { root });

    internal object? CountDescendants(string root) =>
        db.Scalar(
            """
            SELECT count(*) FROM invocations WHERE parent IN (SELECT child FROM run_lineage
                WHERE ancestor=@root)
            """,
            new { root });

    internal object? ReadChildInvocations(string parent, string after) =>
        db.Scalar(
            "SELECT rowid FROM invocations WHERE parent=@parent AND child=@after",
            new { parent, after });

    internal long? ReadClaim(string runId) =>
        db.Scalar<long?>(
            "SELECT 1 FROM invocations WHERE parent=@runId AND consumed=0", new { runId });

    internal long? ReadDelegateSession(string session, string root) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations JOIN runs ON id=child WHERE session=@session AND
                consumed=0 AND root=@root
            """,
            new { session, root });

    internal long? ReadExistingCall(
        string prior,
        string binding,
        string input,
        string? revision,
        string bookmark) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations JOIN runs ON runs.id=child WHERE child=@prior AND
                binding=@binding AND prompt=@input AND contract=@revision AND bookmark=@bookmark
            """,
            new { prior, binding, input, revision, bookmark });

    internal object? ReadExistingCallChild(string parent, string visit, string callKey) =>
        db.Scalar(
            """
            SELECT child FROM invocations WHERE parent=@parent AND visit=@visit AND
                call_key=@callKey
            """,
            new { parent, visit, callKey });

    internal long? ReadForecast(string run, string key) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations
            WHERE parent=@run AND visit='command' AND call_key=@key
            """,
            new { run, key });

    internal long? ReadHasUnsettledChildren(string parent, string visit) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations origin JOIN run_tree tree ON tree.ancestor=origin.child
                JOIN runs ON runs.id=tree.child WHERE origin.root<>origin.child AND
                origin.parent=@parent AND origin.visit=@visit AND (runs.state NOT IN
                ('completed','failed','cancelled','interrupted','uncertain') OR runs.state IN
                ('uncertain','interrupted'))
            """,
            new { parent, visit });

    internal long? ReadHasUnsettledChildrenAncestor(string parent) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM run_tree JOIN runs ON id=child WHERE ancestor=@parent AND
                child!=@parent AND (state NOT IN ('completed','failed','cancelled',
                'interrupted','uncertain') OR state IN ('uncertain','interrupted'))
            """,
            new { parent });

    internal List<InvocationsPageRow> ReadInvocationsPage(
        string parent,
        string? visit,
        string? bookmark,
        long? after,
        int? limit)
    {
        string filter;
        if (after.HasValue)
            filter = "invocations.rowid>@after";
        else if (bookmark != null)
            filter = "visit=@visit AND bookmark=@bookmark";
        else
            filter = "visit=@visit AND consumed=0";
        return db.Query<InvocationsPageRow>(
            $"""
            SELECT parent,root,child,visit, call_key AS CallKey,binding,state,result,
                EXISTS(SELECT 1 FROM runs WHERE id=child AND run_reason='call_output_invalid')
                AS InvalidOutput, (SELECT value FROM block_values WHERE run=child AND
                name='reply.outcome') AS Outcome, (SELECT value FROM block_values WHERE
                run=child AND name='reply.operation') AS Operation FROM
                invocations JOIN runs ON id=child WHERE parent=@parent AND
                {filter} ORDER BY invocations.rowid
                LIMIT @limit
            """,
            new { parent, visit, bookmark, after, limit = limit ?? -1 });
    }

    internal long? ReadMatchesBookmark(string parent, string visit, string bookmark) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations WHERE parent=@parent AND visit=@visit AND
                bookmark=@bookmark AND consumed=0
            """,
            new { parent, visit, bookmark });

    internal long? ReadMatchesBookmarkParent(string parent, string visit, string bookmark) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations WHERE parent=@parent AND visit=@visit AND
                bookmark=@bookmark
            """,
            new { parent, visit, bookmark });

    internal object? ReadNotifyCaller(string id) =>
        db.Scalar("SELECT parent FROM invocations WHERE child=@id AND child<>root", new { id });

    internal object? ReadSessionRun(string run) =>
        db.Scalar(
            """
            SELECT ancestor FROM run_tree JOIN runs ON id=ancestor
            LEFT JOIN invocations i ON i.child=ancestor
            WHERE run_tree.child=@run AND session IS NOT NULL ORDER BY coalesce(i.depth,0) DESC
                LIMIT 1
            """,
            new { run });

    internal long? ReadSubscribeWorkflow(string run) =>
        db.Scalar<long?>("SELECT 1 FROM invocations WHERE root=child AND child=@run", new { run });

    internal object? ReadTreeToolAdmissions(string ancestor) =>
        db.Scalar(
            """
            WITH tree AS (SELECT child FROM run_lineage WHERE ancestor=@ancestor)
            SELECT (SELECT count(*) FROM local_calls WHERE run IN tree) +
                   (SELECT count(*) FROM invocations WHERE tool=1 AND parent IN tree)
            """,
            new { ancestor });

    internal long? ReadWaiting(string parent, string visit) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations WHERE parent=@parent AND visit=@visit AND consumed=0
            """,
            new { parent, visit });

    internal long? Ready(string parent, string visit) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations JOIN runs ON id=child WHERE parent=@parent AND
                visit=@visit AND child<>root AND consumed=0 AND state NOT IN ('completed',
                'failed','cancelled','interrupted','uncertain')
            """,
            new { parent, visit });

    internal List<string> SharedCallBudgetChanged(string root) =>
        db.Query<string>("SELECT child FROM run_lineage WHERE ancestor=@root", new { root });

    internal List<TaskInteractionsRow> TaskInteractions(long offset) =>
        db.Query<TaskInteractionsRow>(
            """
            WITH tasks AS (
                SELECT i.child AS id,b.thread,b.event,i.parent,i.call_key,i.visit FROM
                invocations i
                JOIN run_lineage l ON l.child=i.parent
                JOIN brain_origins o ON o.run=l.ancestor
                JOIN brain_inbox b ON b.event=o.event
                WHERE i.child=i.root AND instr(o.event,' ')=0
            )
            SELECT t.id, q.id AS Question,q.kind, substr(q.title,1,256) AS Title,
                substr(q.description,1,512) AS Description,t.thread
            FROM tasks t JOIN run_tree tree ON t.id=tree.ancestor
            JOIN block_questions q ON q.run=tree.child
            WHERE q.state='pending' ORDER BY q.rowid LIMIT 4 OFFSET @offset
            """,
            new { offset });

    internal List<TaskStatusRow> TaskStatus(
        long offset,
        string workflowPrefix,
        string? parent,
        string? key) =>
        db.Query<TaskStatusRow>(
            """
            WITH tasks AS (
                SELECT i.child AS id,b.thread,b.event,i.parent,i.call_key,i.visit FROM
                invocations i
                JOIN run_lineage l ON l.child=i.parent
                JOIN brain_origins o ON o.run=l.ancestor
                JOIN brain_inbox b ON b.event=o.event
                WHERE i.child=i.root AND instr(o.event,' ')=0
            )
            SELECT r.id,r.workflow,r.version,r.state,r.session, substr(r.result,1,1024) AS
                Outcome , (SELECT q.id FROM block_questions q JOIN run_tree t ON t.child=q.run
            WHERE t.ancestor=r.id AND q.state='pending' LIMIT 1) AS Interaction,tasks.thread,
                tasks.event,s.focus,tasks.parent, tasks.call_key AS CallKey, substr(r.prompt,1,
                128) AS Input, p.session AS ParentSession FROM tasks JOIN runs r ON
                r.id=tasks.id JOIN runs p ON p.id=tasks.parent
            LEFT JOIN followup_subjects s ON s.work=@workflowPrefix||tasks.id
            WHERE r.owner='local' AND (@parent IS NULL OR tasks.parent=@parent)
                AND (@key IS NULL OR (tasks.visit='command' AND tasks.call_key=@key))
            ORDER BY r.rowid DESC LIMIT 8 OFFSET @offset
            """,
            new { offset, workflowPrefix, parent, key });

    internal List<TraceParentRow> TraceParent(string run) =>
        db.Query<TraceParentRow>(
            """
            SELECT root,parent,visit,depth, trace_span AS TraceSpan FROM invocations WHERE
                child=@run
            """,
            new { run });

    internal int InsertAdmitCalls(
        string child,
        string parent,
        string root,
        int depth,
        string visit,
        string callKey,
        string binding,
        string? contract,
        string bookmark,
        bool tool,
        string? traceSpan) =>
        db.Execute(
            """
            INSERT INTO invocations(child,parent,root,depth,visit,call_key,binding,contract,
                bookmark,tool,trace_span,model_attempt) VALUES(@child,@parent,@root,@depth,
                @visit,@callKey,@binding,@contract,@bookmark,@tool,@traceSpan,CASE WHEN @tool
                THEN (SELECT id FROM attempts WHERE run=@parent AND visit=@visit ORDER BY rowid
                DESC LIMIT 1) END)
            """,
            new
            {
                child,
                parent,
                root,
                depth,
                visit,
                callKey,
                binding,
                contract,
                bookmark,
                tool,
                traceSpan,
            });

    internal int UpdateArmCalls(string run, string visit) =>
        db.Execute(
            """
            UPDATE invocations SET armed=1 WHERE parent=@run AND visit=@visit AND consumed=0
            """,
            new { run, visit });

    internal int UpdateAssignChildContext(string root) =>
        db.Execute("UPDATE invocations SET root=child,armed=1 WHERE child=@root", new { root });

    internal int UpdateCancelVisit(string run, string visit) =>
        db.Execute(
            """
            UPDATE invocations SET consumed=1 WHERE parent=@run AND visit=@visit
            """,
            new { run, visit });

    internal int UpdateConsume(string parent, string visit) =>
        db.Execute(
            """
            UPDATE invocations SET consumed=1 WHERE parent=@parent AND visit=@visit AND
                consumed=0
            """,
            new { parent, visit });

    internal int UpdateStartTask(string child) =>
        db.Execute(
            """
            UPDATE invocations SET root=child,armed=1,consumed=1 WHERE child=@child
            """,
            new { child });
}
