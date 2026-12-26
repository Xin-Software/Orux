using Dapper;
using Microsoft.Data.Sqlite;

namespace Orux.Persistence.Sqlite;

internal sealed class RunsMap(SqliteWriteContext db)
{
    internal sealed class Status
    {
        internal long Published { get; init; }
        internal long Active { get; init; }
        internal long Pending { get; init; }
    }

    internal static Status ReadStatusCounts(SqliteConnection connection) =>
        connection.QuerySingle<Status>(
            $"""
            SELECT (SELECT count(*) FROM workflow_files) AS Published,
                   (SELECT count(*) FROM runs WHERE {SqliteToolOperations.Unfinished}) AS Active,
                   (SELECT count(*) FROM block_questions WHERE state='pending') AS Pending
            """);

    internal static bool RequiresDrain(SqliteConnection connection) =>
        connection.ExecuteScalar<long?>(
            $"SELECT 1 FROM runs WHERE {SqliteToolOperations
                .Unfinished} OR state='uncertain' LIMIT 1")
        != null;

    internal bool ProtectsProvider(string name)
    {
        bool snapshots = db.Scalar(
            "SELECT 1 FROM sqlite_master WHERE type='table' AND name='provider_snapshots'") != null;
        string filter = snapshots
            ? " AND (NOT EXISTS (SELECT 1 FROM provider_snapshots WHERE run=runs.id) "
                + "OR EXISTS (SELECT 1 FROM snapshot_providers WHERE run=runs.id "
                + "AND provider=@name))"
            : "";
        return db.Scalar(
            "SELECT 1 FROM runs WHERE " + SqliteToolOperations.Unfinished + filter + " LIMIT 1",
            snapshots ? new { name } : null) != null;
    }

    internal sealed class CurrentWorkRow
    {
        internal string State { get; init; } = null!;
        internal bool Pending { get; init; }
    }

    internal sealed class RunRow
    {
        internal string? Result { get; init; }
        internal string? Session { get; init; }
        internal string? Outcome { get; init; }
        internal string Id { get; init; } = null!;
        internal string Workflow { get; init; } = null!;
        internal string Version { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal string Created { get; init; } = null!;
        internal string ExternalId { get; init; } = null!;
        internal string ExternalRevision { get; init; } = null!;
        internal int ExternalPolls { get; init; }
        internal string Prompt { get; init; } = null!;
        internal bool Omitted { get; init; }
    }

    internal sealed class HistoryRow
    {
        internal string Id { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal sealed class ExecutionsRow
    {
        internal string Id { get; init; } = null!;
        internal long Size { get; init; }
    }

    internal sealed class ExecutionRow
    {
        internal string? CheckpointAt { get; init; }
        internal string? Parent { get; init; }
        internal string? Visit { get; init; }
        internal string Updated { get; init; } = null!;
    }

    internal sealed class RecordChangeRow
    {
        internal long RecordRevision { get; init; }
        internal string State { get; init; } = null!;
    }

    internal sealed class SelectedWorkspaceRow
    {
        internal string? Holder { get; init; }
        internal string? Environment { get; init; }
        internal string Workspace { get; init; } = null!;
        internal string Revision { get; init; } = null!;
    }

    internal sealed class AdmissionReceiptRow
    {
        internal string? ParentSession { get; init; }
        internal string Session { get; init; } = null!;
        internal string Version { get; init; } = null!;
    }

    internal sealed class ResolveEnvironmentRow
    {
        internal string Session { get; init; } = null!;
        internal string Environment { get; init; } = null!;
        internal string Revision { get; init; } = null!;
    }

    internal sealed class CheckoutTreeRow
    {
        internal string Id { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal bool Quiet { get; init; }
        internal bool Busy { get; init; }
    }

    internal sealed class ExpireExecutionsRow
    {
        internal string Id { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal sealed class PriorRow
    {
        internal string Id { get; init; } = null!;
        internal string Fingerprint { get; init; } = null!;
    }

    internal List<AdmissionReceiptRow> AdmissionReceipt(string child, string parent) =>
        db.Query<AdmissionReceiptRow>(
            """
            SELECT c.session, p.session AS ParentSession,c.version FROM runs c JOIN runs p ON
                p.id=@parent WHERE c.id=@child
            """,
            new { child, parent });

    internal List<CheckoutTreeRow> CheckoutTree(string root) =>
        db.Query<CheckoutTreeRow>(
            """
            SELECT id,state, quiet AS Quiet, id IN (SELECT run
                FROM dispatching) AS Busy FROM runs WHERE id=@root OR id IN (SELECT child FROM
                invocations WHERE root=@root)
            """,
            new { root });

    internal List<RunRow> Claim(bool foreground, bool? discovery, bool allowStart) =>
        db.Query<RunRow>(
            """
            SELECT id,workflow,version,state,created,result,session, (SELECT value FROM
                block_values WHERE run=runs.id AND name='reply.outcome' AND
                runs.state='completed') AS Outcome,prompt FROM runs WHERE state IN ('queued',
                'running','resuming','cancelling') AND (state!='queued' OR id NOT IN (SELECT
                child FROM invocations WHERE armed=0)) AND (state!='cancelling' OR NOT
                orux_active_operation(id)) AND (state!='cancelling' OR NOT EXISTS(SELECT 1 FROM
                invocations i JOIN runs c ON c.id=i.child WHERE i.parent=runs.id AND
                i.child<>i.root AND c.state IN ('running','resuming','queued','cancelling',
                'suspended'))) AND id NOT IN (SELECT run FROM dispatching) AND NOT
                EXISTS(SELECT 1 FROM checkout_requests q JOIN checkouts c USING(resource) WHERE
                q.root=coalesce((SELECT root FROM invocations WHERE child=runs.id),runs.id) AND
                c.holder IS NOT NULL AND c.holder<>q.root) AND (NOT @foreground OR id NOT IN
                (SELECT i.child FROM invocations i JOIN invocations d ON d.child=i.root WHERE
                d.root=d.child)) AND (@discovery IS NULL OR @discovery=EXISTS(SELECT 1 FROM
                brain_origins WHERE discovery_item IS NOT NULL AND run=coalesce((SELECT root
                    FROM invocations WHERE
                child=runs.id),runs.id))) AND (@allowStart OR state!='queued' OR id NOT IN
                (SELECT root FROM operating_holds WHERE released IS NULL)) ORDER BY created
                LIMIT 1
            """,
            new { foreground, discovery, allowStart });

    internal long Count() =>
        db.Scalar<long>("SELECT count(*) FROM runs");

    internal List<CurrentWorkRow> CurrentWork(string run, string? id) =>
        db.Query<CurrentWorkRow>(
            """
            SELECT state, EXISTS(
                SELECT 1 FROM block_questions WHERE id=@id AND state='pending'
            ) AS Pending FROM runs WHERE id=@run AND owner='local'
            """,
            new { run, id });

    internal List<RunRow> DueExternal(string due) =>
        db.Query<RunRow>(
            """
            SELECT id,workflow,version,state,created,result,session, (SELECT value FROM
                block_values WHERE run=runs.id AND name='reply.outcome' AND
                runs.state='completed') AS Outcome,remote AS externalId,x.revision AS
                externalRevision,polls AS externalPolls FROM runs JOIN external x ON
                x.run=runs.id WHERE state='suspended' AND due<=@due ORDER BY due LIMIT 1
            """,
            new { due });

    internal List<ExecutionRow> Execution(string id) =>
        db.Query<ExecutionRow>(
            """
            SELECT r.updated, r.checkpoint_at AS CheckpointAt,i.parent,i.visit
            FROM runs r LEFT JOIN invocations i ON i.child=r.id WHERE r.id=@id
            """,
            new { id });

    internal List<ExecutionsRow> Executions(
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

    internal List<ExpireExecutionsRow> ExpireExecutions(string cutoff) =>
        db.Query<ExpireExecutionsRow>(
            """
            SELECT id,state FROM runs WHERE coalesce((SELECT released FROM operating_holds
                WHERE root=id),created)<@cutoff AND (state!='queued' OR NOT EXISTS(SELECT 1
                FROM operating_holds WHERE root=id AND released IS NULL)) AND state IN
                ('queued','running','suspended','resuming') LIMIT 16
            """,
            new { cutoff });

    internal List<RunRow> Get(string id, string owner) =>
        db.Query<RunRow>(
            """
            SELECT id,workflow,version,state,created,result,session, (SELECT value FROM
                block_values WHERE run=runs.id AND name='reply.outcome' AND
                runs.state='completed') AS Outcome FROM runs WHERE id=@id AND owner=@owner
            """,
            new { id, owner });

    internal object? GetOwnerById(string parent) =>
        db.Scalar("SELECT owner FROM runs WHERE id=@parent", new { parent });

    internal object? GetPromptById(string run) =>
        db.Scalar("SELECT prompt FROM runs WHERE id=@run", new { run });

    internal object? GetRecordRevisionById(string run) =>
        db.Scalar("SELECT record_revision FROM runs WHERE id=@run", new { run });

    internal object? GetSessionById(string id) =>
        db.Scalar("SELECT session FROM runs WHERE id=@id", new { id });

    internal object? GetStateById(string run) =>
        db.Scalar("SELECT state FROM runs WHERE id=@run", new { run });

    internal object? GetUpdatedById(string runId) =>
        db.Scalar("SELECT updated FROM runs WHERE id=@runId", new { runId });

    internal object? GetVersionById(string run) =>
        db.Scalar("SELECT version FROM runs WHERE id=@run", new { run });

    internal object? GetWorkflowById(string run) =>
        db.Scalar("SELECT workflow FROM runs WHERE id=@run", new { run });

    internal List<HistoryRow> History(string owner, string workflow, int limit) =>
        db.Query<HistoryRow>(
            """
            SELECT id,state FROM runs WHERE owner=@owner AND workflow=@workflow ORDER BY
                created DESC LIMIT @limit
            """,
            new { owner, workflow, limit });

    internal List<RunRow> List(string owner) =>
        db.Query<RunRow>(
            """
            SELECT id,workflow,version,state,created,result,session, (SELECT value FROM
                block_values WHERE run=runs.id AND name='reply.outcome' AND
                runs.state='completed') AS Outcome,omitted FROM (
                SELECT id,workflow,version,state,created,session,
                    CASE WHEN octet_length(result) <= 65536 THEN result END AS result,
                    coalesce(octet_length(result) > 65536,0) AS omitted
                FROM runs WHERE owner=@owner ORDER BY created DESC LIMIT 100
            ) AS runs ORDER BY created DESC
            """,
            new { owner });

    internal List<PriorRow> Prior(string owner, string key) =>
        db.Query<PriorRow>(
            "SELECT id,fingerprint FROM runs WHERE owner=@owner AND key=@key",
            new { owner, key });

    internal object? ReadCheckAdmission() =>
        db.Scalar(
            """
            SELECT count(*) FROM runs WHERE state IN ('queued','running','resuming','suspended',
                'cancelling')
            """);

    internal object? ReadExecutions(string owner, string after) =>
        db.Scalar(
            "SELECT rowid FROM runs WHERE owner=@owner AND id=@after",
            new { owner, after });

    internal long? ReadGetUsage(string run, string owner) =>
        db.Scalar<long?>("SELECT 1 FROM runs WHERE id=@run AND owner=@owner", new { run, owner });

    internal object? ReadIssue(string run) =>
        db.Scalar(
            """
            SELECT version FROM runs WHERE id=@run
            AND id NOT IN (SELECT child FROM invocations)
            AND id NOT IN (SELECT run FROM grant_runs)
            """,
            new { run });

    internal object? ReadObjectiveProgress(string run) =>
        db.Scalar(
            """
            SELECT max(0,unixepoch()-unixepoch(created)) FROM runs WHERE id=@run
            """,
            new { run });

    internal object? ReadReceiveEvent(string run) =>
        db.Scalar(
            """
            SELECT state FROM runs WHERE id=@run AND version='orux-wait-event-v2'
            """,
            new { run });

    internal object? ReadRemainingAge(string runId) =>
        db.Scalar(
            """
            SELECT coalesce(h.released,r.created) FROM runs r
            LEFT JOIN operating_holds h ON h.root=r.id
            WHERE r.id=coalesce((SELECT root FROM invocations WHERE child=@runId),@runId)
            """,
            new { runId });

    internal object? ReadRunCapacityReached() =>
        db.Scalar(
            """
            SELECT count(*) FROM runs WHERE state NOT IN ('completed','failed','cancelled',
                'interrupted','uncertain')
            """);

    internal long? ReadStatus(string root) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM runs WHERE id=@root AND state IN ('queued','resuming','cancelling')
            """,
            new { root });

    internal object? ReadWorkspace(string run) =>
        db.Scalar(
            """
            SELECT CASE WHEN r.workflow=s.workflow THEN r.session WHEN r.session IS NOT NULL
                THEN r.session||'-'||hex(r.workflow) ELSE r.id END FROM runs r LEFT JOIN
                sessions s ON s.id=r.session WHERE r.id=@run
            """,
            new { run });

    internal long? FindSourceRun(string owner, string run) =>
        db.Scalar<long?>("SELECT 1 FROM runs WHERE owner=@owner AND id=@run", new { owner, run });

    internal List<RecordChangeRow> RecordChange(string run, string owner) =>
        db.Query<RecordChangeRow>(
            """
            SELECT record_revision AS RecordRevision,state FROM runs WHERE id=@run AND
                owner=@owner
            """,
            new { run, owner });

    internal List<ResolveEnvironmentRow> ResolveEnvironment(string id) =>
        db.Query<ResolveEnvironmentRow>(
            """
            SELECT e.id AS Session,e.environment,e.environment_revision AS Revision FROM runs r
                JOIN sessions e
                ON r.session=e.id AND e.environment IS NOT NULL WHERE r.id=@id
            """,
            new { id });

    internal List<RunRow> RunningRecoveries() =>
        db.Query<RunRow>(
            """
            SELECT id,workflow,version,state,created,result,session, (SELECT value FROM
                block_values WHERE run=runs.id AND name='reply.outcome' AND
                runs.state='completed') AS Outcome FROM runs WHERE state='running'
            """);

    internal List<SelectedWorkspaceRow> SelectedWorkspace(string id) =>
        db.Query<SelectedWorkspaceRow>(
            """
            SELECT w.workspace,w.workspace_revision AS Revision,c.holder,w.environment
            FROM runs r JOIN sessions w ON w.id=r.session AND w.workspace IS NOT NULL
            LEFT JOIN checkouts c ON c.resource='session/'||r.session
            WHERE r.id=@id
            """,
            new { id });

    internal List<string> SessionQueueChanged(string run) =>
        db.Query<string>(
            """
            SELECT id FROM runs WHERE session=(SELECT session FROM runs WHERE id=@run) AND
                state='queued'
            """,
            new { run });

    internal List<RunRow> Suspended() =>
        db.Query<RunRow>(
            """
            SELECT id,workflow,version,state,created,result,session, (SELECT value FROM
                block_values WHERE run=runs.id AND name='reply.outcome' AND
                runs.state='completed') AS Outcome FROM runs WHERE state='suspended'
            """);

    internal int InsertRun(
        string id,
        string owner,
        string inputKey,
        string workflow,
        string version,
        string prompt,
        string created,
        string? session,
        string fingerprint,
        string? policy) =>
        db.Execute(
            """
            INSERT INTO runs(id,owner,key,workflow,version,prompt,state,created,result,session,
                updated,fingerprint,policy_revision) VALUES(@id,@owner,@inputKey,@workflow,
                    @version,@prompt,
                'queued',@created,NULL,@session,@created,@fingerprint,@policy)
            """,
            new
            {
                id,
                owner,
                inputKey,
                workflow,
                version,
                prompt,
                created,
                session,
                fingerprint,
                policy,
            });

    internal int UpdateAssignChildContext(string root, string session) =>
        db.Execute("UPDATE runs SET session=@session WHERE id=@root", new { root, session });

    internal int UpdateChange(string id, string state, string? result, string updated) =>
        db.Execute(
            """
            UPDATE runs SET state=@state,result=@result,updated=@updated WHERE id=@id
            """,
            new { id, state, result, updated });

    internal int ReplaceCheckpoint(string run, string checkpointAt) =>
        db.Execute(
            "UPDATE runs SET checkpoint_at=@checkpointAt WHERE id=@run",
            new { run, checkpointAt });

    internal int UpdateRecordRevision(string run) =>
        db.Execute(
            "UPDATE runs SET record_revision=record_revision+1 WHERE id=@run",
            new { run });

    internal string? GetRevisionByRun(string id) =>
        db.Scalar<string>("SELECT policy_revision FROM runs WHERE id=@id", new { id });

    internal int UpdateRecordEnvironments(string revision, string previous) =>
        db.Execute(
            """
            UPDATE runs SET policy_revision=@revision WHERE policy_revision=@previous
            AND state IN ('queued','running','resuming','suspended','cancelling',
                'uncertain','interrupted')
            """,
            new { revision, previous });

    internal string? GetReasonByRun(string id) =>
        db.Scalar<string>("SELECT run_reason FROM runs WHERE id=@id", new { id });

    internal string? CompletionReason(string id, string state) =>
        db.Scalar<string>(
            """
            SELECT run_reason FROM runs WHERE id=@id AND run_reason IS NOT NULL
            UNION ALL SELECT 'operating_allowance_exhausted' FROM operating_holds
            WHERE root=@id AND released IS NULL AND @state='queued' LIMIT 1
            """,
            new { id, state });

    internal void ReplaceReason(string run, string reason) =>
        db.Execute("UPDATE runs SET run_reason=@reason WHERE id=@run", new { run, reason });

    internal int TrySetReason(string run, string reason) =>
        db.Execute(
            "UPDATE runs SET run_reason=@reason WHERE id=@run AND run_reason IS NULL",
            new { run, reason });

    internal void ClearQuiet(string id) =>
        db.Execute("UPDATE runs SET quiet=0 WHERE id=@id AND quiet=1", new { id });

    internal void MarkQuiet(string id) =>
        db.Execute("UPDATE runs SET quiet=1 WHERE id=@id AND quiet=0", new { id });

    internal long ReadTreeActivityCharges(string ancestor) =>
        db.Scalar<long>(
            "SELECT coalesce(sum(activation_count),0) FROM runs WHERE id IN " +
            "(SELECT child FROM run_lineage WHERE ancestor=@ancestor)",
            new { ancestor });

    internal void ChargeActivation(string id) =>
        db.Execute(
            "UPDATE runs SET activation_count=coalesce(activation_count,0)+1 WHERE id=@id",
            new { id });

    internal long? HasExternalFailures(string id) =>
        db.Scalar<long?>("SELECT 1 FROM runs WHERE id=@id AND external_failed=1", new { id });

    internal long? HasRemoteCancellations(string id) =>
        db.Scalar<long?>("SELECT 1 FROM runs WHERE id=@id AND remote_cancelled=1", new { id });

    internal void MarkExternalFailure(string id) =>
        db.Execute("UPDATE runs SET external_failed=1 WHERE id=@id", new { id });

    internal void MarkRemoteCancelled(string id) =>
        db.Execute("UPDATE runs SET remote_cancelled=1 WHERE id=@id", new { id });

    internal string? GetCheckpointByRun(string id) =>
        db.Scalar<string>("SELECT remote_checkpoint FROM runs WHERE id=@id", new { id });

    internal void SetRemoteCheckpoint(string id, string? checkpoint) =>
        db.Execute(
            "UPDATE runs SET remote_checkpoint=@checkpoint WHERE id=@id",
            new { id, checkpoint });

    internal sealed class PinnedLimits
    {
        internal int Calls { get; init; }
        internal int Tools { get; init; }
        internal int Activities { get; init; }
    }

    internal List<PinnedLimits> ExecutionPressure(string id) =>
        db.Query<PinnedLimits>(
            """
            SELECT call_limit AS Calls,tool_limit AS Tools,activity_limit AS Activities
            FROM runs WHERE id=@id AND call_limit IS NOT NULL
            """,
            new { id });

    internal void PinExecutionLimits(string id, int calls, int tools, int activities) =>
        db.Execute(
            "UPDATE runs SET call_limit=@calls,tool_limit=@tools,activity_limit=@activities " +
            "WHERE id=@id AND call_limit IS NULL",
            new { id, calls, tools, activities });
}
