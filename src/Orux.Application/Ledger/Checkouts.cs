using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerToolOperations
{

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
        _ = writer.Commands.Send<SettleProcessCommand, int>(
            new SettleProcessCommand(run, call, access, exitCode, error)).Value;

    /// <summary>Lists the tool contracts available to the run.</summary>
    public object AssignedContracts(string run) =>
        writer.Queries.Get<AssignedContractsQuery, object>(
            new AssignedContractsQuery(run)).Value;

    /// <summary>Resolves the environment and access for a run.</summary>
    public EnvironmentAccess SelectedEnvironment(string run) =>
        writer.Commands.Send<SelectEnvironmentCommand, EnvironmentAccess>(
            new SelectEnvironmentCommand(run)).Value;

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

    internal static string AccessMode(EnvironmentAccess access)
    {
        if (access.Environment is ":host" or ":sandbox")
            return "write";
        if (access.Workspace == null)
            return "none";
        return access.Write ? "write" : "read";
    }

    internal EnvironmentAccess ResolveEnvironment(string run, bool record)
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
            {
                EnvironmentAccess access = Profiles.ProfileAccess(run, row, status);
                if (record)
                    WriteResolution(run, new("environment", row.Id, 1, row.Revision, row.Id[1..]));
                return access;
            }
            Resource? resource = Catalog.Access.Find("environment", row.Id);
            if (
                resource?.Revision != row.Revision
                || resource.Capabilities is not EnvironmentPolicy policy
            )
                throw new InvalidOperationException("environment_revision_changed");
            DemandResource(run, resource.Type, resource.Id);
            if (record)
                WriteResolution(run, resource);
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
