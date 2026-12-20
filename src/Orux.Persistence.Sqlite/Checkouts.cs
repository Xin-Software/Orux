using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private void InitializeCheckouts() =>
        writer.Write(
            () =>
        {
            if (
                writer.Scalar("SELECT 1 FROM sqlite_master WHERE name='checkouts'") == null
                && writer.Scalar(
                    "SELECT 1 FROM runs WHERE session IS NOT NULL AND state IN "
                        + "('queued','running','resuming','suspended','cancelling','uncertain')"
                ) != null
            )
                throw new InvalidDataException(
                    "Drain active sessions and resolve uncertain work on the previous "
                        + "server before enabling checkouts."
                );
            writer.Exec(
                """
                CREATE TABLE IF NOT EXISTS session_environments(session TEXT PRIMARY KEY
                    REFERENCES sessions(id),environment TEXT NOT NULL,revision TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS child_sessions(parent TEXT REFERENCES
                    sessions(id),name TEXT,session TEXT UNIQUE REFERENCES sessions(id),directory
                    TEXT,readonly INTEGER NOT NULL,closed INTEGER NOT NULL DEFAULT 0,PRIMARY
                    KEY(parent,name));
                CREATE TABLE IF NOT EXISTS checkouts(resource TEXT PRIMARY KEY,holder TEXT
                    REFERENCES runs(id),previous TEXT,generation INTEGER NOT NULL DEFAULT 0);
                CREATE TABLE IF NOT EXISTS checkout_requests(root TEXT REFERENCES
                    runs(id),resource TEXT REFERENCES checkouts(resource),seen INTEGER,modified
                    INTEGER DEFAULT 0,PRIMARY KEY(root,resource));
                CREATE TABLE IF NOT EXISTS process_results(call TEXT PRIMARY KEY REFERENCES
                    local_calls(id),environment TEXT,workspace TEXT,access TEXT,exit_code
                    INTEGER,error TEXT);
                CREATE TABLE IF NOT EXISTS quiet_runs(run TEXT PRIMARY KEY REFERENCES runs(id));
                """
            );
            InitializeContexts();
            foreach (
                string root in writer.Rows(
                    "SELECT DISTINCT holder FROM checkouts WHERE holder IS NOT NULL",
                    r => r.GetString(0)
                )
            )
                ReleaseIfIdle(root);
            return 0;
        }
        );

    // Part of Next's write transaction. No partial checkout survives a conflict.
    private void Acquire(string run, bool dispatch = true)
    {
        string root = TraceParent(run).Root;
        if (dispatch)
            writer.Exec("DELETE FROM quiet_runs WHERE run=$0", run);
        if (checkouts.Acquire(root))
        {
            AcquireContext(root);
            foreach (string child in OutstandingDelegates(root))
                AcquireContext(child);
        }
    }

    private bool HoldsCheckout((string Id, string State, bool Quiet, bool Busy) member)
    {
        if (member.Busy || member.State is "uncertain" or "running" or "resuming")
            return true;
        if (member.State is "queued" or "cancelling")
            return true;
        return member.State == "suspended" && !member.Quiet || Ambiguous(member.Id);
    }

    private List<(string Id, string State, bool Quiet, bool Busy)> CheckoutTree(string root) =>
        writer.Rows(
            """
            SELECT id,state,id IN (SELECT run FROM quiet_runs),id IN (SELECT run FROM dispatching)
            FROM runs WHERE id=$0 OR id IN (SELECT child FROM invocations WHERE root=$0)
            """,
            r =>
                (
                    Id: r.GetString(0),
                    State: r.GetString(1),
                    Quiet: r.GetBoolean(2),
                    Busy: r.GetBoolean(3)
                ),
            root
        );

    private void ReleaseIfIdle(string root)
    {
        if (!checkouts.Held(root))
            return;
        List<(string Id, string State, bool Quiet, bool Busy)> tree = CheckoutTree(root);
        if (tree.Any(HoldsCheckout))
            return;
        if (tree.Single(m => m.Id == root).State is "completed" or "suspended")
            PublishContext(root);
        foreach (string child in OutstandingDelegates(root))
            if (tree.Single(m => m.Id == child).State == "suspended")
                PublishContext(child);
        ReleaseCheckout(root);
        if (tree.Single(m => m.Id == root).State is "completed" or "failed" or "cancelled")
            RetireContexts(root);
    }

    private void ReleaseCheckout(string root)
    {
        checkouts.Release(root);
        writer.Changed(root);
        writer.AfterCommit(Wake);
    }

    /// <summary>Records the process outcome for a local call.</summary>
    public void SettleProcess(
        string run,
        string call,
        EnvironmentAccess access,
        int? exitCode,
        string? error
    ) =>
        writer.Write(
            () =>
        {
            if (
                writer.Scalar(
                    "SELECT 1 FROM local_calls WHERE run=$0 AND id=$1 AND intent=1 AND done=0",
                    run,
                    call
                ) == null
            )
                throw new InvalidOperationException("invalid_process_receipt");
            return writer.Exec(
                "INSERT INTO process_results VALUES($0,$1,$2,$3,$4,$5)",
                call,
                access.Environment,
                access.Workspace,
                AccessMode(access),
                exitCode,
                error
            );
        }
        );

    /// <summary>Lists the tool contracts available to the run.</summary>
    public object AssignedContracts(string run)
    {
        lock (writer.Sync)
        {
            (string Run, string Block, string Visit)? block = Catalog.CurrentBlock.Value;
            if (block?.Run != run)
                return Array.Empty<object>();
            WorkflowDesign? design = Catalog.DesignFor(
                writer.Scalar("SELECT version FROM runs WHERE id=$0", run) as string
            );
            var contracts = new List<object>();
            WorkflowRow? row = design?.Rows.SingleOrDefault(r => r.Id == block.Value.Block);
            if (row == null)
                return contracts;
            foreach (string key in row.Tools ?? [])
                if (Catalog.TryCallable(key, out CallableWorkflow? callable))
                {
                    DemandResource(run, "workflow", callable.Name);
                    contracts.Add(
                        new
                        {
                            callable.Name,
                            callable.Description,
                            input = row.CallableParameters(key, callable.Input),
                            callable.Outcomes,
                        }
                    );
                }
            return contracts;
        }
    }

    /// <summary>Resolves the environment and access for a run.</summary>
    public EnvironmentAccess SelectedEnvironment(string run) => ResolveEnvironment(run, true);

    private bool CanWriteProject(string run, EnvironmentPolicy policy)
    {
        if (policy.Workspace == null)
            return false;
        if (SelectedWorkspace(run, false) != policy.Workspace)
            throw new InvalidOperationException("environment_workspace_mismatch");
        if (policy.Access != "write")
            return false;
        try
        {
            DemandResource(run, "workspace-write", policy.Workspace);
            return true;
        }
        catch (InvalidOperationException ex) when (ex.Message == "resource_grant_denied")
        {
            return false;
        }
    }

    private static string AccessMode(EnvironmentAccess access)
    {
        if (access.Environment is ":host" or ":sandbox")
            return "write";
        if (access.Workspace == null)
            return "none";
        return access.Write ? "write" : "read";
    }

    private EnvironmentAccess ResolveEnvironment(string run, bool record)
    {
        lock (writer.Sync)
        {
            string root = TraceParent(run).Root;
            (string Session, string Id, string Revision) row = writer
                .Rows(
                    "SELECT e.session,e.environment,e.revision FROM runs r JOIN "
                        + "session_environments e ON r.session=e.session WHERE r.id=$0",
                    r => (Session: r.GetString(0), Id: r.GetString(1), Revision: r.GetString(2)),
                    SessionRun(run)
                )
                .SingleOrDefault();
            if (row.Id == null || checkouts.Status(root) is not { Held: true } status)
                throw new InvalidOperationException("environment_checkout_required");
            if (row.Id is ":host" or ":sandbox")
                return ProfileAccess(run, row, status, record);
            Resource? resource = Catalog.Resources.SingleOrDefault(
                r =>
                r.Type == "environment" && r.Id == row.Id
            );
            if (
                resource?.Revision != row.Revision
                || resource.Capabilities is not EnvironmentPolicy policy
            )
                throw new InvalidOperationException("environment_revision_changed");
            if (record)
                RecordResource(run, resource);
            else
                DemandResource(run, resource.Type, resource.Id);
            bool write = CanWriteProject(run, policy);
            return new(
                row.Session,
                row.Id,
                row.Revision,
                policy.Workspace,
                write && !DelegatedReadOnly(run),
                status.PotentiallyModified,
                WorkspaceDirectory(run)
            )
            {
                Network = policy.Network,
            };
        }
    }
}
