using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed record CommandBinding(string WorkflowVersion, string EnvironmentId);

internal sealed record GrantScope(string Operation, string Resource);

internal sealed record Grant(
    string Id,
    string? ParentId,
    long ExpiresAt,
    bool CanIssue,
    GrantScope[] Scopes,
    string? BrainVersion,
    int RemainingInputs,
    bool Revoked,
    int Depth
)
{
    public CommandBinding? Command { get; init; }
    public bool Active => !Revoked && ExpiresAt > DateTimeOffset.UtcNow.ToUnixTimeSeconds();
}

public sealed partial class RunStore
{
    private void InitializeGrants() =>
        writer.Exec(
            """
            CREATE TABLE IF NOT EXISTS bearer_grants(
              id TEXT PRIMARY KEY, parent TEXT REFERENCES bearer_grants(id), digest BLOB UNIQUE,
              expires INTEGER NOT NULL, issue INTEGER NOT NULL, scopes TEXT NOT NULL,
              version TEXT, remaining INTEGER NOT NULL, revoked INTEGER NOT NULL, depth INTEGER
            );
            CREATE INDEX IF NOT EXISTS grants_parent ON bearer_grants(parent);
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
            """
        );

    private const string Descendants = """
        WITH RECURSIVE tree(id) AS (
          SELECT id FROM bearer_grants WHERE id=$0 OR ($0 IS NULL AND parent IS NULL)
          UNION ALL SELECT g.id FROM bearer_grants g JOIN tree t ON g.parent=t.id
        )
        """;

    private const string GrantColumns = """
        SELECT id,parent,expires,issue,scopes,version,remaining,revoked,depth,workflow,environment
        FROM bearer_grants LEFT JOIN command_grants ON grant_id=id
        """ + " ";

    private static Grant ReadGrant(SqliteDataReader r) =>
        new(
            r.GetString(0),
            r.IsDBNull(1) ? null : r.GetString(1),
            r.GetInt64(2),
            r.GetBoolean(3),
            JsonSerializer.Deserialize<GrantScope[]>(r.GetString(4))!,
            r.IsDBNull(5) ? null : r.GetString(5),
            r.GetInt32(6),
            r.GetBoolean(7),
            r.GetInt32(8)
        )
        {
            Command = r.IsDBNull(9) ? null : new(r.GetString(9), r.GetString(10)),
        };

    private Grant ActiveGrant(string id)
    {
        Grant? grant = writer.Rows(GrantColumns + "WHERE id=$0", ReadGrant, id).SingleOrDefault();
        return grant is { Active: true } ? grant : throw new ApiError(401, "unauthorized");
    }

    internal string? AuthenticateGrant(string bearer)
    {
        lock (writer.Sync)
            return writer.Scalar(
                "SELECT id FROM bearer_grants WHERE digest=$0 AND revoked=0 AND expires>$1",
                SHA256.HashData(Encoding.UTF8.GetBytes(bearer)),
                DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            ) as string;
    }

    internal bool GrantCurrent(string? id)
    {
        lock (writer.Sync)
            return id == null || writer.Scalar(
                "SELECT 1 FROM bearer_grants WHERE id=$0 AND revoked=0 AND expires>$1",
                id,
                DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            ) != null;
    }

    private void Audit(string? caller, string operation, string? target) =>
        writer.Exec(
            "INSERT INTO grant_audit VALUES($0,$1,$2,$3)",
            Now(),
            caller,
            operation,
            target
        );

    internal void RecordDenial(string id, string method)
    {
        lock (writer.Sync)
            Audit(id, "denied:" + method, null);
    }

    internal void CheckGrant(string id, string operation, string? resource)
    {
        lock (writer.Sync)
        {
            Grant grant = ActiveGrant(id);
            if (operation != "initialize" && !grant.Scopes.Contains(new(operation, resource!)))
                throw new ApiError(403, "forbidden");
            Audit(id, operation, resource);
        }
    }

    // Invoke after deduplication in the inbox admission transaction. A child cannot reset
    // its parent's budget by creating another token.
    internal void ReserveGrantInput(string? id, string conversationId, string version)
    {
        if (id == null)
            return;
        Grant grant = ActiveGrant(id);
        if (grant.BrainVersion != version ||
            !grant.Scopes.Contains(new("brain/send", conversationId)))
            throw new ApiError(403, "forbidden");
        ChargeGrant(grant);
    }

    private bool RunGrantCurrent(string run) => GrantCurrent(
        writer.Scalar("SELECT grant_id FROM grant_runs WHERE run=$0", run) as string
    );

    private void BindGrant(Submission input, string run)
    {
        Grant grant = ActiveGrant(input.GrantId!);
        if (input.BrainEvent == null)
        {
            if (input.SessionId != null || !grant.Scopes.Contains(new("run/submit", input.Version)))
                throw new ApiError(403, "forbidden");
            if (Catalog.DesignFor(input.Version) is not { Callable.Grants.Length: 0 } graph
                || graph.Id != input.Workflow
                || graph.Rows.Any(row => row.Kind is not ("Workflow Input" or "Return")))
                throw new ApiError(403, "forbidden");
            ChargeGrant(grant);
        }
        writer.Exec("INSERT INTO grant_runs VALUES($0,$1)", run, grant.Id);
    }

    private void ChargeGrant(Grant grant)
    {
        int charged = writer.Exec(
            """
            WITH RECURSIVE lineage(id) AS (
              SELECT $0 UNION ALL SELECT parent FROM bearer_grants g JOIN lineage l ON g.id=l.id
              WHERE parent IS NOT NULL
            )
            UPDATE bearer_grants SET remaining=remaining-1
            WHERE id IN lineage AND remaining>0
            """,
            grant.Id
        );
        if (charged != grant.Depth)
            throw new ApiError(429, "grant_exhausted");
    }

    internal object CreateGrant(string? caller, Grant requested) => writer.Write(
        () =>
        {
            if (requested.ExpiresAt <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                throw new ApiError(422, "invalid_expiry");
            int depth = 1;
            if (caller != null)
            {
                Grant parent = ActiveGrant(caller);
                if (!parent.CanIssue || parent.Depth >= 8 || requested.ExpiresAt > parent.ExpiresAt
                    || requested.Scopes.Except(parent.Scopes).Any())
                    throw new ApiError(403, "forbidden");
                if (requested.RemainingInputs > parent.RemainingInputs
                    || (requested.BrainVersion != null
                        && requested.BrainVersion != parent.BrainVersion))
                    throw new ApiError(403, "forbidden");
                depth += parent.Depth;
            }
            Grant grant = requested with { Depth = depth, ParentId = caller };
            string? token = StoreGrant(grant);
            if (grant.Command != null)
                BindCommand(grant.Id, grant.Command);
            return new { token, grant };
        }
    );

    private string? StoreGrant(Grant grant)
    {
        string? token = grant.Command == null
            ? Convert.ToHexString(RandomNumberGenerator.GetBytes(32)) : null;
        writer.Exec(
            "INSERT INTO bearer_grants VALUES($0,$1,$2,$3,$4,$5,$6,$7,0,$8)",
            grant.Id,
            grant.ParentId,
            token == null ? null : SHA256.HashData(Encoding.UTF8.GetBytes(token)),
            grant.ExpiresAt,
            grant.CanIssue,
            JsonSerializer.Serialize(grant.Scopes),
            grant.BrainVersion,
            grant.RemainingInputs,
            grant.Depth
        );
        Audit(grant.ParentId, "token/create", grant.Id);
        return token;
    }

    internal object ManageGrant(string? caller, string operation, string? target) =>
        writer.Write<object>(
            () =>
            {
                Grant? current = caller == null ? null : ActiveGrant(caller);
                if (operation == "token/current")
                {
                    Audit(caller, operation, caller);
                    return current ?? (object)new { id = "operator", canIssue = true };
                }
                if (operation == "token/list")
                {
                    Audit(caller, operation, null);
                    return writer.Rows(
                        Descendants + GrantColumns
                            + "WHERE id IN tree ORDER BY bearer_grants.rowid DESC",
                        ReadGrant,
                        caller
                    );
                }
                Grant visible = writer.Rows(
                    Descendants + GrantColumns + "WHERE id=$1 AND id IN tree",
                    ReadGrant,
                    caller,
                    target
                ).SingleOrDefault() ?? throw new ApiError(404, "unknown_grant");
                if (operation == "token/revoke")
                {
                    writer.Exec(
                        Descendants + "UPDATE bearer_grants SET revoked=1 WHERE id IN tree",
                        target
                    );
                    visible = visible with { Revoked = true };
                }
                Audit(caller, operation, visible.Id);
                return visible;
            }
        );
}
