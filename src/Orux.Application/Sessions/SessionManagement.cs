namespace Orux.Application.Sessions;

internal sealed class SessionManagement(
    IInvocationReader invocationData,
    Catalog Catalog,
    ISessionStateStore checkouts)
{
    internal List<string> OutstandingDelegates(string root) =>
        invocationData.OutstandingDelegates(root);

    internal RunSession NewSession(
        string owner,
        string workflow,
        string? draftVersion,
        string? workspaceId,
        string? environmentId)
    {
        if (workflow.Length > 0 && draftVersion == null)
            Catalog.Version(workflow);
        if (!Domain.Session.HasCapacity(checkouts.Count()))
            throw new ApiError(429, "session_capacity");
        string id = Guid.NewGuid().ToString("N");
        string? environmentRevision = null;
        string? workspaceRevision = null;
        if (environmentId != null)
        {
            Resource resource =
                Catalog
                    .Discover(owner)
                    .SingleOrDefault(r => r.Type == "environment" && r.Id == environmentId)
                ?? throw new ApiError(403, "environment_unavailable");
            if (
                resource.Capabilities is not EnvironmentPolicy policy
                || workspaceId != null && workspaceId != policy.Workspace
            )
                throw new ApiError(422, "environment_workspace_mismatch");
            workspaceId = policy.Workspace;
            environmentRevision = resource.Revision;
        }
        if (workspaceId != null)
        {
            Resource workspace = Catalog.Discover(owner)
                .SingleOrDefault(r => r.Type == "workspace" && r.Id == workspaceId)
                ?? throw new ApiError(403, "workspace_unavailable");
            workspaceRevision = workspace.Revision;
        }
        checkouts.Add(
            new NewSession(
                id,
                owner,
                workflow,
                draftVersion,
                workspaceId,
                workspaceRevision,
                environmentId,
                environmentRevision));
        return checkouts.RequireSession(Catalog, owner, id);
    }

    internal string? BlockingRun(string owner, string session) =>
        checkouts.ReadBlockingRun(owner, session);
}
