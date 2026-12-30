using Orux.Core;

namespace Orux.Application.Sessions;

internal sealed class EnvironmentSelection(
    IExecutionChanges executionChanges,
    IExecutionStore executionData,
    ILedgerSynchronization synchronization,
    BrainProfiles Profiles,
    Catalog Catalog,
    IQueryBus queries,
    ISessionStateStore checkouts,
    SessionsReader sessionsReader)
{
    private bool CanWriteProject(string run, EnvironmentPolicy policy)
    {
        if (policy.Workspace == null)
            return false;
        if (queries.Get<SelectedWorkspaceQuery, string>(
            new(run, false)).Require() != policy.Workspace)
            throw new InvalidOperationException("environment_workspace_mismatch");
        if (policy.Access != "write")
            return false;
        try
        {
            _ = queries.Get<DemandResourceQuery, Unit>(
                new(run, "workspace-write", policy.Workspace)).Require();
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
            string root = queries.Get<TraceParentQuery, InvocationOrigin>(
                new(run)).Require().Root;
            (string Session, string Id, string Revision) row =
                executionData.ResolveEnvironment(sessionsReader.SessionRun(run))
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
            _ = queries.Get<DemandResourceQuery, Unit>(
                new(run, resource.Type, resource.Id)).Require();
            if (record)
                WriteResolution(run, resource);
            bool write = CanWriteProject(run, policy);
            return new(
                row.Session,
                row.Id,
                row.Revision,
                policy.Workspace,
                write && !sessionsReader.DelegatedReadOnly(run),
                status.PotentiallyModified,
                queries.Get<WorkspaceDirectoryQuery, string?>(
                    new(run)).Require())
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
