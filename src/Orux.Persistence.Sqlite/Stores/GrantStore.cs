using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class GrantStore(SqliteWriteContext db)
{
    internal BearerGrantsMap BearerGrants { get; } = new(db);
    internal CustomBrainGrantsMap CustomBrainGrants { get; } = new(db);
    internal CommandGrantsMap CommandGrants { get; } = new(db);
    internal GrantRunsMap GrantRuns { get; } = new(db);
    internal GrantAuditMap GrantAudit { get; } = new(db);

    internal void Initialize() =>
        db.Execute(
            """
            CREATE TABLE IF NOT EXISTS bearer_grants(
              id TEXT PRIMARY KEY, parent TEXT REFERENCES bearer_grants(id), digest BLOB UNIQUE,
              expires INTEGER NOT NULL, issue INTEGER NOT NULL, scopes TEXT NOT NULL,
              version TEXT, remaining INTEGER NOT NULL, revoked INTEGER NOT NULL, depth INTEGER
            );
            CREATE INDEX IF NOT EXISTS grants_parent ON bearer_grants(parent);
            CREATE TABLE IF NOT EXISTS custom_brain_grants(
              approved TEXT PRIMARY KEY REFERENCES bearer_grants(id)
            );
            CREATE TABLE IF NOT EXISTS command_grants(
              grant_id TEXT PRIMARY KEY REFERENCES bearer_grants(id), workflow TEXT NOT NULL,
              environment TEXT NOT NULL, revision TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS command_target ON command_grants(workflow,environment);
            CREATE TABLE IF NOT EXISTS grant_runs(
              run TEXT PRIMARY KEY REFERENCES runs(id), grant_id TEXT REFERENCES bearer_grants(id)
            );
            CREATE TABLE IF NOT EXISTS grant_audit(
              created TEXT NOT NULL, caller TEXT, operation TEXT NOT NULL, target TEXT
            );
            """);

    internal static Grant ReadGrant(BearerGrantsMap.GrantRow r) =>
        new(
            r.Id,
            r.Parent,
            r.Expires,
            r.Issue,
            JsonSerializer.Deserialize<GrantScope[]>(r.Scopes)!,
            r.Version,
            r.Remaining,
            r.Revoked,
            r.Depth)
        {
            ApproveCustomBrain = r.ApproveCustomBrain,
            Command = r.Workflow is null ? null : new(r.Workflow!, r.Environment),
        };

    internal Grant ActiveGrant(string id)
    {
        Grant? grant =
            BearerGrants.ActiveGrant(id).Select(ReadGrant).SingleOrDefault();
        return grant is { Active: true } ? grant : throw new ApiError(401, "unauthorized");
    }
}
