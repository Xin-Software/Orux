using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class SessionStore(SqliteWriteContext db, Catalog catalog)
{
    internal SessionsMap Sessions { get; } = new(db);
    internal PreferencesMap Preferences { get; } = new(db);
    internal SessionProvidersMap SessionProviders { get; } = new(db);
    internal WorkspaceUsageMap WorkspaceUsage { get; } = new(db);
    internal ChildSessionsMap ChildSessions { get; } = new(db);
    internal CheckoutsMap Checkouts { get; } = new(db);
    internal CheckoutRequestsMap CheckoutRequests { get; } = new(db);

    internal RunSession Create(
        string owner,
        string workflow,
        string? draftVersion,
        string? workspaceId,
        string? environmentId)
    {
        if (workflow.Length > 0 && draftVersion == null)
            catalog.Version(workflow);
        if (Sessions.Count() >= 10000)
            throw new ApiError(429, "session_capacity");
        string id = Guid.NewGuid().ToString("N");
        string? environmentRevision = null;
        string? workspaceRevision = null;
        if (environmentId != null)
        {
            Resource resource =
                catalog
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
            Resource workspace = catalog.Discover(owner)
                .SingleOrDefault(r => r.Type == "workspace" && r.Id == workspaceId)
                ?? throw new ApiError(403, "workspace_unavailable");
            workspaceRevision = workspace.Revision;
        }
        Sessions.Insert(
            new SessionsMap.NewSession(
                id,
                owner,
                workflow,
                draftVersion,
                workspaceId,
                workspaceRevision,
                environmentId,
                environmentRevision));
        return Get(owner, id);
    }

    internal List<RunSession> List(string owner, bool archived)
    {
        lock (db.Sync)
            return Sessions.List(owner, archived).Select(r => ReadSession(r) with
            {
                LatestRun = r.LatestWorkflow is null
                ? null
                : new SessionRunSummary(r.LatestWorkflow!, r.State, r.Created),
            }).ToList();
    }

    internal RunSession Get(string owner, string id)
    {
        lock (db.Sync)
            return Sessions.Session(owner, id)
                .Select(ReadSession).SingleOrDefault()
                    ?? throw new ApiError(404, "unknown_session");
    }

    private RunSession ReadSession(SessionsMap.SessionRow r)
    {
        string workflow = r.Workflow;
        bool draft = r.Version is not null;
        string? version = draft
            ? r.Version!
            : catalog.Active.GetValueOrDefault(workflow)
                ?? catalog.Builtins.GetValueOrDefault(workflow);
        return new(r.Id, workflow, r.Revision, version)
        {
            Draft = draft,
            EnvironmentId = r.Environment,
            Title = r.Title,
            Archived = r.Archived,
            Entry = catalog.Entry(version),
            WorkspaceId = r.Workspace,
            Workspace =
                workflow == "workspace-agent"
                || catalog
                    .DesignFor(version)
                    ?.Rows.Any(
                        row =>
                        row.Tools?.Any(t => t is "list_files" or "read_file" or "write_file")
                        == true) == true,
        };
    }

    internal RunSession Label(string owner, string id, string? title, bool? archived) =>
        db.Write(() =>
        {
            RunSession next = Get(owner, id).WithLabel(title, archived, catalog.Secrets);
            Sessions.SetLabel(id, next.Title, next.Archived);
            return next;
        });
}
