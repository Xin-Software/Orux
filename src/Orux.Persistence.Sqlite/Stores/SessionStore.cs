using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class SessionStore(SqliteWriteContext db)
{
    internal SessionsMap Sessions { get; } = new(db);
    internal PreferencesMap Preferences { get; } = new(db);
    internal SessionProvidersMap SessionProviders { get; } = new(db);
    private SessionLabelsMap SessionLabels { get; } = new(db);
    internal SessionWorkspacesMap SessionWorkspaces { get; } = new(db);
    internal WorkspaceUsageMap WorkspaceUsage { get; } = new(db);
    internal DraftSessionsMap DraftSessions { get; } = new(db);
    internal SessionEnvironmentsMap SessionEnvironments { get; } = new(db);
    internal ChildSessionsMap ChildSessions { get; } = new(db);
    internal CheckoutsMap Checkouts { get; } = new(db);
    internal CheckoutRequestsMap CheckoutRequests { get; } = new(db);

    internal string Create(string owner, string workflow, string? draftVersion)
    {
        if (Convert.ToInt64(Sessions.Count()) >= 10000)
            throw new ApiError(429, "session_capacity");
        string id = Guid.NewGuid().ToString("N");
        Sessions.Insert(id, owner, workflow);
        if (draftVersion != null)
            DraftSessions.Insert(id, draftVersion);
        return id;
    }

    internal void SetLabel(string id, string? title, bool archived) =>
        SessionLabels.Upsert(id, title, archived);
}
