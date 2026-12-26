using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ToolCommands
{
    internal void InitializeCheckouts() =>
        writer.Write(
            () =>
        {
            writer.Execute(
                """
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
                """);
            Sessions.InitializeContexts();
            foreach (
                string root in writer.Session.Checkouts.InitializeCheckouts()
            )
                ReleaseIfIdle(root);
            return 0;
        });

    // Part of Next's write transaction. No partial checkout survives a conflict.
    internal void Acquire(string run, bool dispatch = true)
    {
        string root = Calls.TraceParent(run).Root;
        if (dispatch)
            writer.Execution.Runs.ClearQuiet(run);
        if (checkouts.Acquire(root))
        {
            Sessions.AcquireContext(root);
            foreach (string child in Sessions.OutstandingDelegates(root))
                Sessions.AcquireContext(child);
        }
    }

    private bool HoldsCheckout((string Id, string State, bool Quiet, bool Busy) member)
    {
        if (member.Busy || member.State is "uncertain" or "running" or "resuming")
            return true;
        if (member.State is "queued" or "cancelling")
            return true;
        return member.State == "suspended" && !member.Quiet || Runs.Ambiguous(member.Id);
    }

    internal List<(string Id, string State, bool Quiet, bool Busy)> CheckoutTree(string root) =>
        writer.Execution.Runs.CheckoutTree(root).Select(r =>
            (
                Id: r.Id,
                State: r.State,
                Quiet: r.Quiet,
                Busy: r.Busy)).ToList();

    internal void ReleaseIfIdle(string root)
    {
        if (!checkouts.Held(root))
            return;
        List<(string Id, string State, bool Quiet, bool Busy)> tree = CheckoutTree(root);
        if (tree.Any(HoldsCheckout))
            return;
        if (tree.Single(m => m.Id == root).State is "completed" or "suspended")
            Sessions.PublishContext(root);
        foreach (string child in Sessions.OutstandingDelegates(root))
            if (tree.Single(m => m.Id == child).State == "suspended")
                Sessions.PublishContext(child);
        ReleaseCheckout(root);
        if (tree.Single(m => m.Id == root).State is "completed" or "failed" or "cancelled")
            Sessions.RetireContexts(root);
    }

    internal void ReleaseCheckout(string root)
    {
        checkouts.Release(root);
        writer.Changed(root);
        writer.AfterCommit(Runs.Wake);
    }

    /// <summary>Records the process outcome for a local call.</summary>
    public void SettleProcess(
        string run,
        string call,
        EnvironmentAccess access,
        int? exitCode,
        string? error) =>
        writer.Write(
            () =>
        {
            if (
                writer.Dispatch.LocalCalls.ReadSettleProcess(run, call) == null
            )
                throw new InvalidOperationException("invalid_process_receipt");
            return writer.Dispatch.ProcessResults.InsertSettleProcess(
                       call,
                       access.Environment,
                       access.Workspace,
                       AccessMode(access),
                       exitCode,
                       error);
        });

    /// <summary>Lists the tool contracts available to the run.</summary>
    public object AssignedContracts(string run)
    {
        lock (writer.Sync)
        {
            (string Run, string Block, string Visit)? block = Catalog.CurrentBlock.Value;
            if (block?.Run != run)
                return Array.Empty<object>();
            WorkflowDesign? design = Catalog.DesignFor(
                writer.Execution.Runs.GetVersionById(run) as string);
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
                        });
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
            string root = Calls.TraceParent(run).Root;
            (string Session, string Id, string Revision) row =
                writer.Execution.Runs.ResolveEnvironment(Sessions.SessionRun(run))
                    .Select(r => (Session: r.Session, Id: r.Environment, Revision: r.Revision))
                        .SingleOrDefault();
            if (row.Id == null || checkouts.Status(root) is not { Held: true } status)
                throw new InvalidOperationException("environment_checkout_required");
            if (row.Id is ":host" or ":sandbox")
                return Profiles.ProfileAccess(run, row, status, record);
            Resource? resource = Catalog.Access.Find("environment", row.Id);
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
                write && !Sessions.DelegatedReadOnly(run),
                status.PotentiallyModified,
                Sessions.WorkspaceDirectory(run))
            {
                Network = policy.Network,
            };
        }
    }
}
