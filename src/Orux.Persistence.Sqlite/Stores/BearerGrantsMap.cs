using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Orux.Persistence.Sqlite;

[LedgerTable("BearerGrants")]
internal sealed partial class SqliteGrantStore
{
    public Grant? Load(string id) =>
        db.Query<GrantProjection>(
            """
            SELECT id,parent,expires,issue,scopes,version,remaining,revoked,depth,
                   workflow,environment, id IN (SELECT approved FROM custom_brain_grants) AS
                ApproveCustomBrain FROM bearer_grants LEFT JOIN command_grants ON grant_id=id
                WHERE id=@id
            """,
            new { id }).Select(ReadGrant).SingleOrDefault();

    public Grant? CommandParent(
        string version,
        string environment,
        string revision,
        long expires) =>
        db.Query<GrantProjection>(
            """
            SELECT id,parent,expires,issue,scopes,version,remaining,revoked,depth,
                   workflow,environment, id IN (SELECT approved FROM custom_brain_grants) AS
                ApproveCustomBrain FROM bearer_grants LEFT JOIN command_grants ON grant_id=id
                WHERE workflow=@version AND environment=@environment AND revision=@revision AND
                revoked=0 AND expires>@expires
            """,
            new { version, environment, revision, expires }).Select(ReadGrant).SingleOrDefault();

    public Grant? FindVisible(string? caller, string? target) =>
        db.Query<GrantProjection>(
            """
            WITH RECURSIVE tree(id) AS (
              SELECT id FROM bearer_grants WHERE id=@caller OR (@caller IS NULL AND parent IS
                NULL)
              UNION ALL SELECT g.id FROM bearer_grants g JOIN tree t ON g.parent=t.id
            )SELECT id,parent,expires,issue,scopes,version,remaining,revoked,depth,
                   workflow,environment, id IN (SELECT approved FROM custom_brain_grants) AS
                ApproveCustomBrain FROM bearer_grants LEFT JOIN command_grants ON grant_id=id
                WHERE id=@target AND id IN tree
            """,
            new { caller, target }).Select(ReadGrant).SingleOrDefault();

    public List<Grant> ListVisible(string? caller) =>
        db.Query<GrantProjection>(
            """
            WITH RECURSIVE tree(id) AS (
              SELECT id FROM bearer_grants WHERE id=@caller OR (@caller IS NULL AND parent IS
                NULL)
              UNION ALL SELECT g.id FROM bearer_grants g JOIN tree t ON g.parent=t.id
            )SELECT id,parent,expires,issue,scopes,version,remaining,revoked,depth,
                   workflow,environment, id IN (SELECT approved FROM custom_brain_grants) AS
                ApproveCustomBrain FROM bearer_grants LEFT JOIN command_grants ON grant_id=id
                WHERE id IN tree ORDER BY bearer_grants.rowid DESC
            """,
            new { caller }).ConvertAll(ReadGrant);

    public string? Authenticate(byte[] digest, long expires) =>
        db.Scalar<string>(
            """
            SELECT id FROM bearer_grants WHERE digest=@digest AND revoked=0 AND expires>@expires
            """,
            new { digest, expires });

    public bool IsCurrent(string id, long expires) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM bearer_grants WHERE id=@id AND revoked=0 AND expires>@expires
            """,
            new { id, expires }) != null;

    private int InsertStoreGrant(
        string grantId,
        string? parent,
        byte[]? digest,
        long expires,
        bool issue,
        string scopes,
        string? version,
        int remaining,
        int depth) =>
        db.Execute(
            """
            INSERT INTO bearer_grants(id, parent, digest, expires, issue, scopes, version,
                remaining, revoked, depth) VALUES(@grantId,@parent,@digest,@expires,@issue,
                @scopes,@version,@remaining,0,@depth)
            """,
            new
            {
                grantId,
                parent,
                digest,
                expires,
                issue,
                scopes,
                version,
                remaining,
                depth,
            });

    public bool TryChargeLineage(AccessGrant grant) =>
        db.Execute(
            """
            WITH RECURSIVE lineage(id) AS (
              SELECT @grantId UNION ALL SELECT parent FROM bearer_grants g JOIN lineage l ON
                g.id=l.id
              WHERE parent IS NOT NULL
            )
            UPDATE bearer_grants SET remaining=remaining-1
            WHERE id IN lineage AND remaining>0
            """,
            new { grantId = grant.Id }) == grant.Depth;

    public void RevokeTree(string? target) =>
        db.Execute(
            """
            WITH RECURSIVE tree(id) AS (
              SELECT id FROM bearer_grants WHERE id=@target OR (@target IS NULL AND parent IS
                NULL)
              UNION ALL SELECT g.id FROM bearer_grants g JOIN tree t ON g.parent=t.id
            )UPDATE bearer_grants SET revoked=1 WHERE id IN tree
            """,
            new { target });

    private static Grant ReadGrant(GrantProjection r) =>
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

    /// <summary>Projects grant data from bearer grants.</summary>
    private sealed class GrantProjection
    {
        /// <summary>Gets the parent.</summary>
        public string? Parent { get; init; }
        /// <summary>Gets the version.</summary>
        public string? Version { get; init; }
        /// <summary>Gets the workflow.</summary>
        public string? Workflow { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the expires.</summary>
        public long Expires { get; init; }
        /// <summary>Indicates whether issue applies.</summary>
        public bool Issue { get; init; }
        /// <summary>Gets the scopes.</summary>
        public string Scopes { get; init; } = null!;
        /// <summary>Gets the remaining.</summary>
        public int Remaining { get; init; }
        /// <summary>Indicates whether revoked applies.</summary>
        public bool Revoked { get; init; }
        /// <summary>Gets the depth.</summary>
        public int Depth { get; init; }
        /// <summary>Indicates whether approve custom brain applies.</summary>
        public bool ApproveCustomBrain { get; init; }
        /// <summary>Gets the environment.</summary>
        public string Environment { get; init; } = null!;
    }

    public void Add(Grant grant, string? token) =>
        InsertStoreGrant(
            grant.Id,
            grant.ParentId,
            token == null ? null : SHA256.HashData(Encoding.UTF8.GetBytes(token)),
            grant.ExpiresAt,
            grant.CanIssue,
            JsonSerializer.Serialize(grant.Scopes),
            grant.BrainVersion,
            grant.RemainingInputs,
            grant.Depth);
}
