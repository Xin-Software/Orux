namespace Orux.Persistence.Sqlite;

internal sealed class SqliteToolApprovalsMap(SqliteWriteContext db) : ToolApprovalsMap
{

    internal override object? ReadToolInvocations(string run, string after) =>
        db.Scalar(
            """
            WITH tools AS (
                SELECT c.id,c.run,c.visit,c.tool,c.status,c.started,c.settled,c.intent,c.done,
                    EXISTS(SELECT 1 FROM tool_approvals WHERE call=c.id) approved,
                    c.result,r.state run_state,
                    'registered' kind,NULL child,NULL call_key,
                    c.evidence_availability,c.model_attempt
                FROM local_calls c JOIN runs r ON r.id=c.run WHERE c.run=@run
                UNION ALL
                SELECT i.child,i.parent,i.visit,i.binding,r.state,r.created,
                    CASE WHEN r.state IN ('completed','failed','cancelled') THEN r.updated END,
                    r.state!='queued',r.state IN ('completed','failed','cancelled'),
                    0,NULL,r.state,
                    'workflow',i.child,substr(i.call_key,instr(i.call_key,'/')+1),
                    'unavailable',i.model_attempt
                FROM invocations i JOIN runs r ON r.id=i.child WHERE i.parent=@run AND i.tool=1
            ) SELECT started FROM tools WHERE id=@after
            """,
            new { run, after });

    internal override List<ToolInvocationRow> ToolInvocations(
        string run,
        string? after,
        string? start,
        int pageLimit) =>
        db.Query<ToolInvocationRow>(
            """
            WITH tools AS (
                SELECT c.id,c.run,c.visit,c.tool,c.status,c.started,c.settled,c.intent,c.done,
                    EXISTS(SELECT 1 FROM tool_approvals WHERE call=c.id) approved,
                    c.result,r.state run_state,
                    'registered' kind,NULL child,NULL call_key,
                    c.evidence_availability,c.model_attempt
                FROM local_calls c JOIN runs r ON r.id=c.run WHERE c.run=@run
                UNION ALL
                SELECT i.child,i.parent,i.visit,i.binding,r.state,r.created,
                    CASE WHEN r.state IN ('completed','failed','cancelled') THEN r.updated END,
                    r.state!='queued',r.state IN ('completed','failed','cancelled'),
                    0,NULL,r.state,
                    'workflow',i.child,substr(i.call_key,instr(i.call_key,'/')+1),
                    'unavailable',i.model_attempt
                FROM invocations i JOIN runs r ON r.id=i.child WHERE i.parent=@run AND i.tool=1
            )SELECT tools.id,tools.run,tools.visit,tools.tool,tools.status,tools.started,
                tools.settled,tools.intent,tools.done,tools.approved,tools.result,
                tools.run_state AS RunState,tools.kind,tools.child, tools.call_key AS CallKey,
                tools.evidence_availability AS EvidenceAvailability, tools.model_attempt AS
                ModelAttempt ,p.environment,p.workspace,p.access, p.exit_code AS ExitCode,
                p.error
                     FROM tools LEFT JOIN process_results p ON p.call=tools.id WHERE @after IS
                     NULL OR started>@start OR (started=@start AND id>@after)
             ORDER BY started,id LIMIT @pageLimit
            """,
            new { run, after, start, pageLimit });

    internal override int InsertStageToolApproval(string visit, string digest) =>
        db.Execute(
            """
            INSERT INTO tool_approvals(visit, digest, call) VALUES(@visit,@digest,NULL)
            """,
            new { visit, digest });

    internal override int UpdateConsumeToolApproval(
        string call,
        string digest,
        string id,
        string run,
        string expires,
        string visit) =>
        db.Execute(
            """
            UPDATE tool_approvals SET call=@call
            WHERE call IS NULL AND digest=@digest AND visit=@id AND EXISTS
            (SELECT 1 FROM block_questions q JOIN runs r ON r.id=q.run
             WHERE q.id=@id AND q.run=@run AND q.visit=@visit AND q.state='resolved'
            AND q.answer='approve' AND q.expires>@expires)
            """,
            new { call, digest, id, run, expires, visit });
}
