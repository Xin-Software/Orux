namespace Orux.Persistence.Sqlite;

internal sealed class LocalCallsMap(SqliteWriteContext db)
{
    internal sealed class ToolEvidenceRow
    {
        internal string? Result { get; init; }
        internal string EvidenceAvailability { get; init; } = null!;
    }

    internal sealed class RecentCommandsRow
    {
        internal string? Settled { get; init; }
        internal int? ExitCode { get; init; }
        internal string Id { get; init; } = null!;
        internal string Status { get; init; } = null!;
        internal string Started { get; init; } = null!;
    }

    internal sealed class TranscriptRow
    {
        internal string? Result { get; init; }
        internal string? Reason { get; init; }
        internal long? Revision { get; init; }
        internal string Id { get; init; } = null!;
        internal string Prompt { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal string Tools { get; init; } = null!;
        internal bool Omitted { get; init; }
        internal string Invocations { get; init; } = null!;
    }

    internal object? ReadDirectUsage(string run) =>
        db.Scalar(
            """
            SELECT (SELECT count(*) FROM local_calls WHERE run=@run) +
                (SELECT count(*) FROM invocations WHERE parent=@run AND tool=1)
            """,
            new { run });

    internal object? ReadExecutionPressure(string run) =>
        db.Scalar(
            """
            SELECT action FROM (
                SELECT tool action,started FROM local_calls WHERE run=@run
                UNION ALL SELECT r.workflow,r.created FROM invocations i
                JOIN runs r ON r.id=i.child WHERE i.parent=@run AND i.tool=1
            ) ORDER BY started DESC LIMIT 1
            """,
            new { run });

    internal long? ReadHasCommand(string? runId, bool failedOnly) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM local_calls c JOIN process_results p ON p.call=c.id
            WHERE c.run=@runId AND c.tool='shell' AND (NOT @failedOnly OR p.exit_code!=0) LIMIT
                1
            """,
            new { runId, failedOnly });

    internal long? ReadOperationUncertain(string run, string visit) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM local_calls WHERE run=@run AND (visit=@visit OR visit IS NULL) AND
                done=0 AND (intent=1 OR id IN (SELECT call FROM tool_approvals WHERE call IS
                NOT NULL))
            """,
            new { run, visit });

    internal long? ReadRequest(string run, string call, string sessionId) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM local_calls c JOIN runs r ON r.id=c.run
            WHERE c.run=@run AND c.id=@call AND c.intent=1 AND c.done=0
                AND c.tool='shell' AND r.session=@sessionId
            """,
            new { run, call, sessionId });

    internal long? ReadSettleProcess(string run, string call) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM local_calls WHERE run=@run AND id=@call AND intent=1 AND done=0
            """,
            new { run, call });

    internal object? ReadSnapshot(string run) =>
        db.Scalar(
            "SELECT count(*) FROM local_calls WHERE run=@run AND status='failed'",
            new { run });

    internal List<RecentCommandsRow> RecentCommands(string run) =>
        db.Query<RecentCommandsRow>(
            """
            SELECT c.id,c.status, p.exit_code AS ExitCode,c.started,c.settled
            FROM local_calls c LEFT JOIN process_results p ON p.call=c.id
            WHERE c.run=@run AND c.tool='shell' ORDER BY c.rowid DESC LIMIT 8
            """,
            new { run });

    internal List<ToolEvidenceRow> ToolEvidence(string run, string invocation) =>
        db.Query<ToolEvidenceRow>(
            """
            SELECT evidence_availability AS EvidenceAvailability,result FROM local_calls WHERE
                run=@run AND id=@invocation
            """,
            new { run, invocation });

    internal List<TranscriptRow> Transcript(string id, string owner, string? shell) =>
        db.Query<TranscriptRow>(
            """
            SELECT id, CASE WHEN octet_length(prompt)>65536 THEN '[Large input omitted]'
                ELSE prompt END AS Prompt, CASE WHEN octet_length(result)<=65536 THEN result
                END AS Result,state, (SELECT json_group_array(label) FROM (
                SELECT 'tool.' || status || COALESCE(' ' || tool,'') AS label
                FROM local_calls WHERE run=t.id ORDER BY rowid LIMIT 32
            )) AS Tools, coalesce(octet_length(result)>65536,0) AS Omitted, (SELECT
                json_group_array(json_object(
                'id',id,'status',status,'availability',evidence_availability,
                'command',json_extract(result,'$.command'),
                'output',json_extract(result,'$.result'),
                'reason',json_extract(result,'$.reason')
            )) FROM (
                SELECT id,status,evidence_availability,result FROM (
                    SELECT rowid AS position,id,status,evidence_availability,result
                    FROM local_calls WHERE run=t.id AND tool=@shell ORDER BY rowid DESC LIMIT 32
                ) ORDER BY position
            )) AS Invocations, (SELECT run_reason FROM runs WHERE id=t.id) AS Reason, (SELECT
                revision FROM operator_memories WHERE run=t.id) AS Revision FROM (SELECT rowid
                AS position,id,prompt,result,state FROM runs
                WHERE session=@id AND owner=@owner ORDER BY rowid DESC LIMIT 16) t ORDER BY
                position
            """,
            new { id, owner, shell });

    internal int InsertAdmitLocalCall(
        string id,
        string run,
        string? visit,
        string? tool,
        string started) =>
        db.Execute(
            """
            INSERT INTO local_calls(id,run,intent,done,visit,tool,started,status,model_attempt)
                VALUES(@id,@run,0,0,@visit,@tool,@started,'admitted',(SELECT id FROM attempts
                WHERE run=@run AND visit=@visit ORDER BY rowid DESC LIMIT 1))
            """,
            new { id, run, visit, tool, started });

    internal int UpdateDispatchLocalCall(string run, string call) =>
        db.Execute(
            """
            UPDATE local_calls SET intent=1,status='dispatched' WHERE run=@run AND id=@call AND
                done=0 AND intent=0
            """,
            new { run, call });

    internal int UpdateEndLocalCall(
        string run,
        string call,
        bool completed,
        string now,
        string? body,
        string availability) =>
        db.Execute(
            """
            UPDATE local_calls SET done=@completed OR EXISTS(SELECT 1 FROM process_results WHERE
                    call=local_calls.id),
            settled=CASE WHEN @completed OR EXISTS(SELECT 1 FROM process_results WHERE
                        call=local_calls.id) OR (intent=0 AND NOT EXISTS(SELECT 1 FROM
                        tool_approvals WHERE call=local_calls.id)) THEN @now END,
            status=CASE WHEN @completed THEN 'completed' WHEN EXISTS(SELECT 1 FROM
                        process_results WHERE call=local_calls.id) THEN 'failed'
            WHEN intent=1 OR EXISTS(SELECT 1 FROM tool_approvals WHERE call=local_calls.id)
                    THEN 'uncertain' ELSE 'failed' END,
                result=@body,evidence_availability=@availability
            WHERE run=@run AND id=@call AND done=0
            """,
            new { run, call, completed, now, body, availability });

    internal int UpdateExpireEvidence(string run) =>
        db.Execute(
            """
            UPDATE local_calls SET result=NULL,evidence_availability='expired' WHERE run=@run
            """,
            new { run });

    internal int UpdateInvokeServiceName(string call, string settled) =>
        db.Execute(
            """
            UPDATE local_calls SET done=1,status='completed',settled=@settled WHERE id=@call
            """,
            new { call, settled });

    internal void InsertBeginCommand(string call, string digest)
    {
        if (db.Execute(
            "UPDATE local_calls SET command_digest=@digest " +
            "WHERE id=@call AND command_digest IS NULL",
            new { call, digest }) != 1)
            throw new InvalidDataException("Missing or previously recorded command.");
    }
}
