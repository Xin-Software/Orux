using Dapper;
using Microsoft.Data.Sqlite;

namespace Orux.Persistence.Sqlite;

[LedgerTable("Runs")]
internal sealed partial class SqliteExecutionStore
{
    internal const string Unfinished =
        "state IN ('queued','running','resuming','suspended','cancelling')";

    internal static StatusProjection ReadStatusCounts(SqliteConnection connection) =>
        connection.QuerySingle<StatusProjection>(
            $"""
            SELECT (SELECT count(*) FROM workflow_files) AS Published,
                   (SELECT count(*) FROM runs WHERE {Unfinished}) AS Active,
                   (SELECT count(*) FROM block_questions WHERE state='pending') AS Pending
            """);

    internal static bool RequiresDrain(SqliteConnection connection) =>
        connection.ExecuteScalar<long?>(
            $"SELECT 1 FROM runs WHERE {Unfinished} OR state='uncertain' LIMIT 1")
        != null;

    public bool ProtectsProvider(string name)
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

    public List<AdmissionReceiptProjection> AdmissionReceipt(string child, string parent) =>
        db.Query<AdmissionReceiptProjection>(
            """
            SELECT c.session, p.session AS ParentSession,c.version FROM runs c JOIN runs p ON
                p.id=@parent WHERE c.id=@child
            """,
            new { child, parent });

    public List<CheckoutTreeProjection> CheckoutTree(string root) =>
        db.Query<CheckoutTreeProjection>(
            """
            SELECT id,state, quiet AS Quiet, id IN (SELECT run
                FROM dispatching) AS Busy FROM runs WHERE id=@root OR id IN (SELECT child FROM
                invocations WHERE root=@root)
            """,
            new { root });

    public List<CurrentWorkProjection> CurrentWork(string run, string? id) =>
        db.Query<CurrentWorkProjection>(
            """
            SELECT state, EXISTS(
                SELECT 1 FROM block_questions WHERE id=@id AND state='pending'
            ) AS Pending FROM runs WHERE id=@run AND owner='local'
            """,
            new { run, id });

    public List<ExecutionProjection> Execution(string id) =>
        db.Query<ExecutionProjection>(
            """
            SELECT r.updated, r.checkpoint_at AS CheckpointAt,i.parent,i.visit
            FROM runs r LEFT JOIN invocations i ON i.child=r.id WHERE r.id=@id
            """,
            new { id });

    public List<ExecutionsProjection> Executions(
        string owner,
        long cursor,
        string? workflow,
        string? status,
        int pageLimit) =>
        db.Query<ExecutionsProjection>(
            """
            SELECT id , coalesce(octet_length(result),0) AS Size FROM runs WHERE owner=@owner
                AND rowid<@cursor
            AND (@workflow IS NULL OR workflow=@workflow) AND (@status IS NULL OR state=@status)
            ORDER BY rowid DESC LIMIT @pageLimit
            """,
            new { owner, cursor, workflow, status, pageLimit });

    public List<ExpireExecutionsProjection> ExpireExecutionsRuns(string cutoff) =>
        db.Query<ExpireExecutionsProjection>(
            """
            SELECT id,state FROM runs WHERE coalesce((SELECT released FROM operating_holds
                WHERE root=id),created)<@cutoff AND (state!='queued' OR NOT EXISTS(SELECT 1
                FROM operating_holds WHERE root=id AND released IS NULL)) AND state IN
                ('queued','running','suspended','resuming') LIMIT 16
            """,
            new { cutoff });

    public string? GetOwnerById(string parent) =>
        db.Scalar<string>("SELECT owner FROM runs WHERE id=@parent", new { parent });

    public string? GetPromptById(string run) =>
        db.Scalar<string>("SELECT prompt FROM runs WHERE id=@run", new { run });

    public long? GetRecordRevisionById(string run) =>
        db.Scalar<long?>("SELECT record_revision FROM runs WHERE id=@run", new { run });

    public string? GetSessionById(string id) =>
        db.Scalar<string>("SELECT session FROM runs WHERE id=@id", new { id });

    public string? GetStateById(string run) =>
        db.Scalar<string>("SELECT state FROM runs WHERE id=@run", new { run });

    public string? GetUpdatedById(string runId) =>
        db.Scalar<string>("SELECT updated FROM runs WHERE id=@runId", new { runId });

    public string? GetVersionById(string run) =>
        db.Scalar<string>("SELECT version FROM runs WHERE id=@run", new { run });

    public string? GetWorkflowById(string run) =>
        db.Scalar<string>("SELECT workflow FROM runs WHERE id=@run", new { run });

    public List<HistoryProjection> History(string owner, string workflow, int limit) =>
        db.Query<HistoryProjection>(
            """
            SELECT id,state FROM runs WHERE owner=@owner AND workflow=@workflow ORDER BY
                created DESC LIMIT @limit
            """,
            new { owner, workflow, limit });

    public long? ReadExecutions(string owner, string after) =>
        db.Scalar<long?>(
            "SELECT rowid FROM runs WHERE owner=@owner AND id=@after",
            new { owner, after });

    public bool OwnsRun(string run, string owner) =>
        db.Scalar<long?>(
            "SELECT 1 FROM runs WHERE id=@run AND owner=@owner",
            new { run, owner }) != null;

    public string? ReadIssue(string run) =>
        db.Scalar<string>(
            """
            SELECT version FROM runs WHERE id=@run
            AND id NOT IN (SELECT child FROM invocations)
            AND id NOT IN (SELECT run FROM grant_runs)
            """,
            new { run });

    public long? ReadObjectiveProgress(string run) =>
        db.Scalar<long?>(
            """
            SELECT max(0,unixepoch()-unixepoch(created)) FROM runs WHERE id=@run
            """,
            new { run });

    public string? ReadReceiveEventRuns(string run) =>
        db.Scalar<string>(
            """
            SELECT state FROM runs WHERE id=@run AND version='orux-wait-event-v2'
            """,
            new { run });

    public string? ReadRemainingAge(string runId) =>
        db.Scalar<string>(
            """
            SELECT coalesce(h.released,r.created) FROM runs r
            LEFT JOIN operating_holds h ON h.root=r.id
            WHERE r.id=coalesce((SELECT root FROM invocations WHERE child=@runId),@runId)
            """,
            new { runId });

    public string? ReadWorkspace(string run) =>
        db.Scalar<string>(
            """
            SELECT CASE WHEN r.workflow=s.workflow THEN r.session WHEN r.session IS NOT NULL
                THEN r.session||'-'||hex(r.workflow) ELSE r.id END FROM runs r LEFT JOIN
                sessions s ON s.id=r.session WHERE r.id=@run
            """,
            new { run });

    public bool FindSourceRun(string owner, string run) =>
        db.Scalar<long?>(
            "SELECT 1 FROM runs WHERE owner=@owner AND id=@run",
            new { owner, run }) != null;

    public ExecutionRecordChange? RecordChange(string run, string owner) =>
        db.Query<RecordChangeProjection>(
            """
            SELECT record_revision AS RecordRevision,state FROM runs WHERE id=@run AND
                owner=@owner
            """,
            new { run, owner }).Select(r =>
                new ExecutionRecordChange(run, r.RecordRevision, r.State)).SingleOrDefault();

    public List<ResolveEnvironmentProjection> ResolveEnvironment(string id) =>
        db.Query<ResolveEnvironmentProjection>(
            """
            SELECT e.id AS Session,e.environment,e.environment_revision AS Revision FROM runs r
                JOIN sessions e
                ON r.session=e.id AND e.environment IS NOT NULL WHERE r.id=@id
            """,
            new { id });

    public List<SelectedWorkspaceProjection> SelectedWorkspace(string id) =>
        db.Query<SelectedWorkspaceProjection>(
            """
            SELECT w.workspace,w.workspace_revision AS Revision,c.holder,w.environment
            FROM runs r JOIN sessions w ON w.id=r.session AND w.workspace IS NOT NULL
            LEFT JOIN checkouts c ON c.resource='session/'||r.session
            WHERE r.id=@id
            """,
            new { id });

    public List<string> SessionQueueChanged(string run) =>
        db.Query<string>(
            """
            SELECT id FROM runs WHERE session=(SELECT session FROM runs WHERE id=@run) AND
                state='queued'
            """,
            new { run });

    public void AssignSession(string root, string session) =>
        db.Execute("UPDATE runs SET session=@session WHERE id=@root", new { root, session });

    public void ChangeState(string id, string state, string? result, string updated) =>
        db.Execute(
            """
            UPDATE runs SET state=@state,result=@result,updated=@updated WHERE id=@id
            """,
            new { id, state, result, updated });

    public void ReplaceCheckpoint(string run, string checkpointAt) =>
        db.Execute(
            "UPDATE runs SET checkpoint_at=@checkpointAt WHERE id=@run",
            new { run, checkpointAt });

    internal static void AdvanceRecordRevision(SqliteWriteContext db, string run) =>
        db.Execute(
            "UPDATE runs SET record_revision=record_revision+1 WHERE id=@run",
            new { run });

    public string? GetRevisionByRun(string id) =>
        db.Scalar<string>("SELECT policy_revision FROM runs WHERE id=@id", new { id });

    public void RecordEnvironmentChanges(string revision, string previous) =>
        db.Execute(
            """
            UPDATE runs SET policy_revision=@revision WHERE policy_revision=@previous
            AND state IN ('queued','running','resuming','suspended','cancelling',
                'uncertain','interrupted')
            """,
            new { revision, previous });

    public string? GetReasonByRun(string id) =>
        db.Scalar<string>("SELECT run_reason FROM runs WHERE id=@id", new { id });

    public void ReplaceReason(string run, string reason) =>
        db.Execute("UPDATE runs SET run_reason=@reason WHERE id=@run", new { run, reason });

    public int TrySetReason(string run, string reason) =>
        db.Execute(
            "UPDATE runs SET run_reason=@reason WHERE id=@run AND run_reason IS NULL",
            new { run, reason });

    public void ClearQuiet(string id) =>
        db.Execute("UPDATE runs SET quiet=0 WHERE id=@id AND quiet=1", new { id });

    public void MarkQuiet(string id) =>
        db.Execute("UPDATE runs SET quiet=1 WHERE id=@id AND quiet=0", new { id });

    public long ReadTreeActivityCharges(string ancestor) =>
        db.Scalar<long>(
            "SELECT coalesce(sum(activation_count),0) FROM runs WHERE id IN " +
            "(SELECT child FROM run_lineage WHERE ancestor=@ancestor)",
            new { ancestor });

    public void ChargeActivation(string id) =>
        db.Execute(
            "UPDATE runs SET activation_count=coalesce(activation_count,0)+1 WHERE id=@id",
            new { id });

    public bool HasExternalFailures(string id) =>
        db.Scalar<long?>(
            "SELECT 1 FROM runs WHERE id=@id AND external_failed=1",
            new { id }) != null;

    public bool HasRemoteCancellations(string id) =>
        db.Scalar<long?>(
            "SELECT 1 FROM runs WHERE id=@id AND remote_cancelled=1",
            new { id }) != null;

    public void MarkExternalFailure(string id) =>
        db.Execute("UPDATE runs SET external_failed=1 WHERE id=@id", new { id });

    public void MarkRemoteCancelled(string id) =>
        db.Execute("UPDATE runs SET remote_cancelled=1 WHERE id=@id", new { id });

    public string? GetCheckpointByRun(string id) =>
        db.Scalar<string>("SELECT remote_checkpoint FROM runs WHERE id=@id", new { id });

    public void SetRemoteCheckpoint(string id, string? checkpoint) =>
        db.Execute(
            "UPDATE runs SET remote_checkpoint=@checkpoint WHERE id=@id",
            new { id, checkpoint });

    public List<PinnedLimitsProjection> ExecutionPressureRuns(string id) =>
        db.Query<PinnedLimitsProjection>(
            """
            SELECT call_limit AS Calls,tool_limit AS Tools,activity_limit AS Activities
            FROM runs WHERE id=@id AND call_limit IS NOT NULL
            """,
            new { id });

    public void PinExecutionLimits(string id, int calls, int tools, int activities) =>
        db.Execute(
            "UPDATE runs SET call_limit=@calls,tool_limit=@tools,activity_limit=@activities " +
            "WHERE id=@id AND call_limit IS NULL",
            new { id, calls, tools, activities });

    /// <summary>Projects record change data from runs.</summary>
    private sealed class RecordChangeProjection
    {
        /// <summary>Gets the record revision.</summary>
        public long RecordRevision { get; init; }
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
    }
}
