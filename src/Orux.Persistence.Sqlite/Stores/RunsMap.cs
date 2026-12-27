using Dapper;
using Microsoft.Data.Sqlite;

namespace Orux.Persistence.Sqlite;

internal sealed class SqliteRunsMap(SqliteWriteContext db) : RunsMap
{
    internal const string Unfinished =
        "state IN ('queued','running','resuming','suspended','cancelling')";

    internal static Status ReadStatusCounts(SqliteConnection connection) =>
        connection.QuerySingle<Status>(
            $"""
            SELECT (SELECT count(*) FROM workflow_files) AS Published,
                   (SELECT count(*) FROM runs WHERE {Unfinished}) AS Active,
                   (SELECT count(*) FROM block_questions WHERE state='pending') AS Pending
            """);

    internal static bool RequiresDrain(SqliteConnection connection) =>
        connection.ExecuteScalar<long?>(
            $"SELECT 1 FROM runs WHERE {Unfinished} OR state='uncertain' LIMIT 1")
        != null;

    public override bool ProtectsProvider(string name)
    {
        bool snapshots = db.Scalar(
            "SELECT 1 FROM sqlite_master WHERE type='table' AND name='provider_snapshots'") != null;
        string filter = snapshots
            ? " AND (NOT EXISTS (SELECT 1 FROM provider_snapshots WHERE run=runs.id) "
                + "OR EXISTS (SELECT 1 FROM snapshot_providers WHERE run=runs.id "
                + "AND provider=@name))"
            : "";
        return db.Scalar(
            "SELECT 1 FROM runs WHERE " + Unfinished + filter + " LIMIT 1",
            snapshots ? new { name } : null) != null;
    }

    public override List<AdmissionReceiptRow> AdmissionReceipt(string child, string parent) =>
        db.Query<AdmissionReceiptRow>(
            """
            SELECT c.session, p.session AS ParentSession,c.version FROM runs c JOIN runs p ON
                p.id=@parent WHERE c.id=@child
            """,
            new { child, parent });

    public override List<CheckoutTreeRow> CheckoutTree(string root) =>
        db.Query<CheckoutTreeRow>(
            """
            SELECT id,state, quiet AS Quiet, id IN (SELECT run
                FROM dispatching) AS Busy FROM runs WHERE id=@root OR id IN (SELECT child FROM
                invocations WHERE root=@root)
            """,
            new { root });

    public override List<CurrentWorkRow> CurrentWork(string run, string? id) =>
        db.Query<CurrentWorkRow>(
            """
            SELECT state, EXISTS(
                SELECT 1 FROM block_questions WHERE id=@id AND state='pending'
            ) AS Pending FROM runs WHERE id=@run AND owner='local'
            """,
            new { run, id });

    public override List<ExecutionRow> Execution(string id) =>
        db.Query<ExecutionRow>(
            """
            SELECT r.updated, r.checkpoint_at AS CheckpointAt,i.parent,i.visit
            FROM runs r LEFT JOIN invocations i ON i.child=r.id WHERE r.id=@id
            """,
            new { id });

    public override List<ExecutionsRow> Executions(
        string owner,
        long cursor,
        string? workflow,
        string? status,
        int pageLimit) =>
        db.Query<ExecutionsRow>(
            """
            SELECT id , coalesce(octet_length(result),0) AS Size FROM runs WHERE owner=@owner
                AND rowid<@cursor
            AND (@workflow IS NULL OR workflow=@workflow) AND (@status IS NULL OR state=@status)
            ORDER BY rowid DESC LIMIT @pageLimit
            """,
            new { owner, cursor, workflow, status, pageLimit });

    public override List<ExpireExecutionsRow> ExpireExecutions(string cutoff) =>
        db.Query<ExpireExecutionsRow>(
            """
            SELECT id,state FROM runs WHERE coalesce((SELECT released FROM operating_holds
                WHERE root=id),created)<@cutoff AND (state!='queued' OR NOT EXISTS(SELECT 1
                FROM operating_holds WHERE root=id AND released IS NULL)) AND state IN
                ('queued','running','suspended','resuming') LIMIT 16
            """,
            new { cutoff });

    public override object? GetOwnerById(string parent) =>
        db.Scalar("SELECT owner FROM runs WHERE id=@parent", new { parent });

    public override object? GetPromptById(string run) =>
        db.Scalar("SELECT prompt FROM runs WHERE id=@run", new { run });

    public override object? GetRecordRevisionById(string run) =>
        db.Scalar("SELECT record_revision FROM runs WHERE id=@run", new { run });

    public override object? GetSessionById(string id) =>
        db.Scalar("SELECT session FROM runs WHERE id=@id", new { id });

    public override object? GetStateById(string run) =>
        db.Scalar("SELECT state FROM runs WHERE id=@run", new { run });

    public override object? GetUpdatedById(string runId) =>
        db.Scalar("SELECT updated FROM runs WHERE id=@runId", new { runId });

    public override object? GetVersionById(string run) =>
        db.Scalar("SELECT version FROM runs WHERE id=@run", new { run });

    public override object? GetWorkflowById(string run) =>
        db.Scalar("SELECT workflow FROM runs WHERE id=@run", new { run });

    public override List<HistoryRow> History(string owner, string workflow, int limit) =>
        db.Query<HistoryRow>(
            """
            SELECT id,state FROM runs WHERE owner=@owner AND workflow=@workflow ORDER BY
                created DESC LIMIT @limit
            """,
            new { owner, workflow, limit });

    public override object? ReadExecutions(string owner, string after) =>
        db.Scalar(
            "SELECT rowid FROM runs WHERE owner=@owner AND id=@after",
            new { owner, after });

    public override long? ReadGetUsage(string run, string owner) =>
        db.Scalar<long?>("SELECT 1 FROM runs WHERE id=@run AND owner=@owner", new { run, owner });

    public override object? ReadIssue(string run) =>
        db.Scalar(
            """
            SELECT version FROM runs WHERE id=@run
            AND id NOT IN (SELECT child FROM invocations)
            AND id NOT IN (SELECT run FROM grant_runs)
            """,
            new { run });

    public override object? ReadObjectiveProgress(string run) =>
        db.Scalar(
            """
            SELECT max(0,unixepoch()-unixepoch(created)) FROM runs WHERE id=@run
            """,
            new { run });

    public override object? ReadReceiveEvent(string run) =>
        db.Scalar(
            """
            SELECT state FROM runs WHERE id=@run AND version='orux-wait-event-v2'
            """,
            new { run });

    public override object? ReadRemainingAge(string runId) =>
        db.Scalar(
            """
            SELECT coalesce(h.released,r.created) FROM runs r
            LEFT JOIN operating_holds h ON h.root=r.id
            WHERE r.id=coalesce((SELECT root FROM invocations WHERE child=@runId),@runId)
            """,
            new { runId });

    public override object? ReadWorkspace(string run) =>
        db.Scalar(
            """
            SELECT CASE WHEN r.workflow=s.workflow THEN r.session WHEN r.session IS NOT NULL
                THEN r.session||'-'||hex(r.workflow) ELSE r.id END FROM runs r LEFT JOIN
                sessions s ON s.id=r.session WHERE r.id=@run
            """,
            new { run });

    public override long? FindSourceRun(string owner, string run) =>
        db.Scalar<long?>("SELECT 1 FROM runs WHERE owner=@owner AND id=@run", new { owner, run });

    public override List<RecordChangeRow> RecordChange(string run, string owner) =>
        db.Query<RecordChangeRow>(
            """
            SELECT record_revision AS RecordRevision,state FROM runs WHERE id=@run AND
                owner=@owner
            """,
            new { run, owner });

    public override List<ResolveEnvironmentRow> ResolveEnvironment(string id) =>
        db.Query<ResolveEnvironmentRow>(
            """
            SELECT e.id AS Session,e.environment,e.environment_revision AS Revision FROM runs r
                JOIN sessions e
                ON r.session=e.id AND e.environment IS NOT NULL WHERE r.id=@id
            """,
            new { id });

    public override List<SelectedWorkspaceRow> SelectedWorkspace(string id) =>
        db.Query<SelectedWorkspaceRow>(
            """
            SELECT w.workspace,w.workspace_revision AS Revision,c.holder,w.environment
            FROM runs r JOIN sessions w ON w.id=r.session AND w.workspace IS NOT NULL
            LEFT JOIN checkouts c ON c.resource='session/'||r.session
            WHERE r.id=@id
            """,
            new { id });

    public override List<string> SessionQueueChanged(string run) =>
        db.Query<string>(
            """
            SELECT id FROM runs WHERE session=(SELECT session FROM runs WHERE id=@run) AND
                state='queued'
            """,
            new { run });

    public override int UpdateAssignChildContext(string root, string session) =>
        db.Execute("UPDATE runs SET session=@session WHERE id=@root", new { root, session });

    public override int UpdateChange(string id, string state, string? result, string updated) =>
        db.Execute(
            """
            UPDATE runs SET state=@state,result=@result,updated=@updated WHERE id=@id
            """,
            new { id, state, result, updated });

    public override int ReplaceCheckpoint(string run, string checkpointAt) =>
        db.Execute(
            "UPDATE runs SET checkpoint_at=@checkpointAt WHERE id=@run",
            new { run, checkpointAt });

    public override int UpdateRecordRevision(string run) =>
        db.Execute(
            "UPDATE runs SET record_revision=record_revision+1 WHERE id=@run",
            new { run });

    public override string? GetRevisionByRun(string id) =>
        db.Scalar<string>("SELECT policy_revision FROM runs WHERE id=@id", new { id });

    public override int UpdateRecordEnvironments(string revision, string previous) =>
        db.Execute(
            """
            UPDATE runs SET policy_revision=@revision WHERE policy_revision=@previous
            AND state IN ('queued','running','resuming','suspended','cancelling',
                'uncertain','interrupted')
            """,
            new { revision, previous });

    public override string? GetReasonByRun(string id) =>
        db.Scalar<string>("SELECT run_reason FROM runs WHERE id=@id", new { id });

    public override void ReplaceReason(string run, string reason) =>
        db.Execute("UPDATE runs SET run_reason=@reason WHERE id=@run", new { run, reason });

    public override int TrySetReason(string run, string reason) =>
        db.Execute(
            "UPDATE runs SET run_reason=@reason WHERE id=@run AND run_reason IS NULL",
            new { run, reason });

    public override void ClearQuiet(string id) =>
        db.Execute("UPDATE runs SET quiet=0 WHERE id=@id AND quiet=1", new { id });

    public override void MarkQuiet(string id) =>
        db.Execute("UPDATE runs SET quiet=1 WHERE id=@id AND quiet=0", new { id });

    public override long ReadTreeActivityCharges(string ancestor) =>
        db.Scalar<long>(
            "SELECT coalesce(sum(activation_count),0) FROM runs WHERE id IN " +
            "(SELECT child FROM run_lineage WHERE ancestor=@ancestor)",
            new { ancestor });

    public override void ChargeActivation(string id) =>
        db.Execute(
            "UPDATE runs SET activation_count=coalesce(activation_count,0)+1 WHERE id=@id",
            new { id });

    public override long? HasExternalFailures(string id) =>
        db.Scalar<long?>("SELECT 1 FROM runs WHERE id=@id AND external_failed=1", new { id });

    public override long? HasRemoteCancellations(string id) =>
        db.Scalar<long?>("SELECT 1 FROM runs WHERE id=@id AND remote_cancelled=1", new { id });

    public override void MarkExternalFailure(string id) =>
        db.Execute("UPDATE runs SET external_failed=1 WHERE id=@id", new { id });

    public override void MarkRemoteCancelled(string id) =>
        db.Execute("UPDATE runs SET remote_cancelled=1 WHERE id=@id", new { id });

    public override string? GetCheckpointByRun(string id) =>
        db.Scalar<string>("SELECT remote_checkpoint FROM runs WHERE id=@id", new { id });

    public override void SetRemoteCheckpoint(string id, string? checkpoint) =>
        db.Execute(
            "UPDATE runs SET remote_checkpoint=@checkpoint WHERE id=@id",
            new { id, checkpoint });

    public override List<PinnedLimits> ExecutionPressure(string id) =>
        db.Query<PinnedLimits>(
            """
            SELECT call_limit AS Calls,tool_limit AS Tools,activity_limit AS Activities
            FROM runs WHERE id=@id AND call_limit IS NOT NULL
            """,
            new { id });

    public override void PinExecutionLimits(string id, int calls, int tools, int activities) =>
        db.Execute(
            "UPDATE runs SET call_limit=@calls,tool_limit=@tools,activity_limit=@activities " +
            "WHERE id=@id AND call_limit IS NULL",
            new { id, calls, tools, activities });
}
