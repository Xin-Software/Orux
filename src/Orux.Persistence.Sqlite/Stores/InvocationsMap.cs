namespace Orux.Persistence.Sqlite;

[LedgerTable("Invocations")]
internal sealed partial class SqliteInvocationStore
{
    public List<CancelChildrenProjection> CancelChildren(string id) =>
        db.Query<CancelChildrenProjection>(
            """
            SELECT child,state FROM invocations JOIN runs ON child=id WHERE parent=@id AND
                child<>root AND state IN ('running','queued','resuming','suspended')
            """,
            new { id });

    public List<CancelVisitProjection> CancelVisit(string run, string visit) =>
        db.Query<CancelVisitProjection>(
            """
            SELECT child,state FROM invocations JOIN runs ON id=child WHERE parent=@run AND
                visit=@visit AND child<>root AND state IN ('queued','running','resuming',
                'suspended')
            """,
            new { run, visit });

    public List<long> ChildInvocations(string parent, long cursor, int pageLimit) =>
        db.Query<long>(
            """
            SELECT coalesce(octet_length(result),0) FROM invocations JOIN runs ON id=child
            WHERE parent=@parent AND invocations.rowid>@cursor ORDER BY invocations.rowid LIMIT
                @pageLimit
            """,
            new { parent, cursor, pageLimit });

    public List<string> ChildProjectionChanged(string run) =>
        db.Query<string>("SELECT parent FROM invocations WHERE child=@run", new { run });

    public List<string> DescendantProjectionChanged(string run) =>
        db.Query<string>("SELECT ancestor FROM run_lineage WHERE child=@run", new { run });

    public string? GetBindingByChild(string run) =>
        db.Scalar<string>("SELECT binding FROM invocations WHERE child=@run", new { run });

    public long? GetDepthByChild(string parent) =>
        db.Scalar<long?>("SELECT depth FROM invocations WHERE child=@parent", new { parent });

    public string? GetRootByChild(string parent) =>
        db.Scalar<string>("SELECT root FROM invocations WHERE child=@parent", new { parent });

    public bool HasChild(string run) =>
        db.Scalar<long?>("SELECT 1 FROM invocations WHERE child=@run", new { run }) != null;

    public bool HasParent(string parent) =>
        db.Scalar<long?>("SELECT 1 FROM invocations WHERE parent=@parent", new { parent }) != null;

    public List<InvocationPolicyCurrentProjection> InvocationPolicyCurrent(string run) =>
        db.Query<InvocationPolicyCurrentProjection>(
            """
            SELECT binding,contract,owner,parent FROM run_lineage JOIN invocations ON
                invocations.child=ancestor JOIN runs ON runs.id=ancestor WHERE
                run_lineage.child=@run
            """,
            new { run });

    public List<ObjectiveProgressProjection> ObjectiveProgressInvocations(string run) =>
        db.Query<ObjectiveProgressProjection>(
            """
            SELECT r.id,r.workflow,r.state FROM invocations i
            JOIN runs r ON r.id=i.child WHERE i.parent=@run
            ORDER BY r.created DESC LIMIT 8
            """,
            new { run });

    public List<string> OutstandingDelegates(string root) =>
        db.Query<string>(
            """
            SELECT child FROM invocations JOIN runs ON id=child WHERE root=@root AND consumed=0
                AND session IS NOT NULL AND state IN
                ('suspended','resuming','running','cancelling')
            """,
            new { root });

    public bool HasAmbiguousEffects(string run) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM run_tree JOIN runs ON id=child WHERE ancestor=@run AND child!=@run
                AND state IN ('uncertain','interrupted')
            """,
            new { run }) != null;

    public bool IsTaskSession(string run, string session) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations i JOIN runs r ON i.child=r.id
            WHERE i.root=i.child AND i.visit='command' AND i.child=@run AND r.session=@session
            """,
            new { run, session }) != null;

    public bool HasExhaustedBudget(string runId) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM run_lineage l JOIN runs r ON r.id=l.child
            WHERE l.ancestor=@runId AND r.run_reason='weekly_budget_exhausted'
            """,
            new { runId }) != null;

    public string? FindBudgetRoot(string run) =>
        db.Scalar<string>(
            """
            WITH RECURSIVE chain(id) AS (
                SELECT @run UNION ALL SELECT parent FROM invocations JOIN chain ON child=id
            )
            SELECT id FROM chain WHERE NOT EXISTS(SELECT 1 FROM invocations WHERE child=id)
            """,
            new { run });

    public string? ReadCapacityWait(string root) =>
        db.Scalar<string>(
            """
            SELECT r.run_reason FROM run_lineage l JOIN runs r ON r.id=l.child
            WHERE l.ancestor=@root AND r.run_reason IN ('discovery_request_limit',
                'weekly_budget_exhausted')
            ORDER BY r.run_reason DESC LIMIT 1
            """,
            new { root });

    public bool HasStoppedAncestor(string parent) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM run_tree JOIN runs ON id=ancestor WHERE child=@parent AND state IN
                ('completed','failed','cancelled','interrupted','uncertain','cancelling')
            """,
            new { parent }) != null;

    public long CountActiveDescendants(string root) =>
        db.Scalar<long>(
            """
            SELECT count(*) FROM invocations JOIN runs ON child=id WHERE parent IN (SELECT
                child FROM run_lineage WHERE ancestor=@root) AND state NOT IN ('completed',
                'failed','cancelled','interrupted','uncertain')
            """,
            new { root });

    public long CountDescendants(string root) =>
        db.Scalar<long>(
            """
            SELECT count(*) FROM invocations WHERE parent IN (SELECT child FROM run_lineage
                WHERE ancestor=@root)
            """,
            new { root });

    public long? ReadChildInvocations(string parent, string after) =>
        db.Scalar<long?>(
            "SELECT rowid FROM invocations WHERE parent=@parent AND child=@after",
            new { parent, after });

    public bool HasUnconsumedCalls(string runId) =>
        db.Scalar<long?>(
            "SELECT 1 FROM invocations WHERE parent=@runId AND consumed=0", new { runId }) != null;

    public bool HasOutstandingDelegate(string session, string root) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations JOIN runs ON id=child WHERE session=@session AND
                consumed=0 AND root=@root
            """,
            new { session, root }) != null;

    public bool HasInvocation(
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
            new { prior, binding, input, revision, bookmark }) != null;

    public string? ReadExistingCallChild(string parent, string visit, string callKey) =>
        db.Scalar<string>(
            """
            SELECT child FROM invocations WHERE parent=@parent AND visit=@visit AND
                call_key=@callKey
            """,
            new { parent, visit, callKey });

    public bool HasForecastCall(string run, string key) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations
            WHERE parent=@run AND visit='command' AND call_key=@key
            """,
            new { run, key }) != null;

    public bool HasUnsettledChildren(string parent, string visit) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations origin JOIN run_tree tree ON tree.ancestor=origin.child
                JOIN runs ON runs.id=tree.child WHERE origin.root<>origin.child AND
                origin.parent=@parent AND origin.visit=@visit AND (runs.state NOT IN
                ('completed','failed','cancelled','interrupted','uncertain') OR runs.state IN
                ('uncertain','interrupted'))
            """,
            new { parent, visit }) != null;

    public bool HasUnsettledDescendants(string parent) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM run_tree JOIN runs ON id=child WHERE ancestor=@parent AND
                child!=@parent AND (state NOT IN ('completed','failed','cancelled',
                'interrupted','uncertain') OR state IN ('uncertain','interrupted'))
            """,
            new { parent }) != null;

    public List<InvocationsPageProjection> ReadInvocationsPage(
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
        return db.Query<InvocationsPageProjection>(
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

    public bool MatchesBookmark(string parent, string visit, string bookmark) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations WHERE parent=@parent AND visit=@visit AND
                bookmark=@bookmark AND consumed=0
            """,
            new { parent, visit, bookmark }) != null;

    public bool HasParentBookmark(
        string parent,
        string visit,
        string bookmark) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations WHERE parent=@parent AND visit=@visit AND
                bookmark=@bookmark
            """,
            new { parent, visit, bookmark }) != null;

    public string? ReadNotifyCaller(string id) =>
        db.Scalar<string>(
            "SELECT parent FROM invocations WHERE child=@id AND child<>root",
            new { id });

    public string? ReadSessionRun(string run) =>
        db.Scalar<string>(
            """
            SELECT ancestor FROM run_tree JOIN runs ON id=ancestor
            LEFT JOIN invocations i ON i.child=ancestor
            WHERE run_tree.child=@run AND session IS NOT NULL ORDER BY coalesce(i.depth,0) DESC
                LIMIT 1
            """,
            new { run });

    public bool IsIndependentInvocation(string run) =>
        db.Scalar<long?>(
            "SELECT 1 FROM invocations WHERE root=child AND child=@run",
            new { run }) != null;

    public long CountTreeToolAdmissions(string ancestor) =>
        db.Scalar<long>(
            """
            WITH tree AS (SELECT child FROM run_lineage WHERE ancestor=@ancestor)
            SELECT (SELECT count(*) FROM local_calls WHERE run IN tree) +
                   (SELECT count(*) FROM invocations WHERE tool=1 AND parent IN tree)
            """,
            new { ancestor });

    public bool IsWaiting(string parent, string visit) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations WHERE parent=@parent AND visit=@visit AND consumed=0
            """,
            new { parent, visit }) != null;

    public bool Ready(string parent, string visit) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM invocations JOIN runs ON id=child WHERE parent=@parent AND
                visit=@visit AND child<>root AND consumed=0 AND state NOT IN ('completed',
                'failed','cancelled','interrupted','uncertain')
            """,
            new { parent, visit }) != null;

    public List<string> SharedCallBudgetChanged(string root) =>
        db.Query<string>("SELECT child FROM run_lineage WHERE ancestor=@root", new { root });

    public List<TaskInteractionsProjection> TaskInteractions(long offset) =>
        db.Query<TaskInteractionsProjection>(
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

    public List<TaskStatusProjection> TaskStatus(
        long offset,
        string workflowPrefix,
        string? parent,
        string? key) =>
        db.Query<TaskStatusProjection>(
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

    public List<TraceParentProjection> TraceParent(string run) =>
        db.Query<TraceParentProjection>(
            """
            SELECT root,parent,visit,depth, trace_span AS TraceSpan FROM invocations WHERE
                child=@run
            """,
            new { run });

    public void AdmitChild(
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

    public void ArmCalls(string run, string visit) =>
        db.Execute(
            """
            UPDATE invocations SET armed=1 WHERE parent=@run AND visit=@visit AND consumed=0
            """,
            new { run, visit });

    public void SetChildContext(string root) =>
        db.Execute("UPDATE invocations SET root=child,armed=1 WHERE child=@root", new { root });

    public void CancelInvocations(string run, string visit) =>
        db.Execute(
            """
            UPDATE invocations SET consumed=1 WHERE parent=@run AND visit=@visit
            """,
            new { run, visit });

    public void ConsumeCalls(string parent, string visit) =>
        db.Execute(
            """
            UPDATE invocations SET consumed=1 WHERE parent=@parent AND visit=@visit AND
                consumed=0
            """,
            new { parent, visit });

    public void StartTask(string child) =>
        db.Execute(
            """
            UPDATE invocations SET root=child,armed=1,consumed=1 WHERE child=@child
            """,
            new { child });
}
