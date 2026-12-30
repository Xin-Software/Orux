using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed class EnvironmentSelection(
    IExecutionChanges executionChanges,
    IExecutionStore executionData,
    ILedgerSynchronization synchronization,
    BrainProfiles Profiles,
    Catalog Catalog,
    LedgerSessions Sessions,
    ISessionStateStore checkouts,
    ResourceAccess resourceAccess,
    InvocationHistory invocationHistory)
{
    private bool CanWriteProject(string run, EnvironmentPolicy policy)
    {
        if (policy.Workspace == null)
            return false;
        if (resourceAccess.SelectedWorkspace(run, false) != policy.Workspace)
            throw new InvalidOperationException("environment_workspace_mismatch");
        if (policy.Access != "write")
            return false;
        try
        {
            resourceAccess.DemandResource(run, "workspace-write", policy.Workspace);
            return true;
        }
        catch (InvalidOperationException ex) when (ex.Message == "resource_grant_denied")
        {
            return false;
        }
    }

    internal EnvironmentAccess ResolveEnvironment(string run, bool record)
    {
        lock (synchronization.Sync)
        {
            string root = invocationHistory.TraceParent(run).Root;
            (string Session, string Id, string Revision) row =
                executionData.ResolveEnvironment(Sessions.SessionRun(run))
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
            resourceAccess.DemandResource(run, resource.Type, resource.Id);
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

    internal void WriteResolution(string run, Resource resource)
    {
        executionData.WriteResolution(
            run,
            resource.Type,
            resource.Id,
            resource.Revision);
        executionChanges.Changed(run);
    }
}
