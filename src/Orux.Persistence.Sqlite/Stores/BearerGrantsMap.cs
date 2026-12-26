namespace Orux.Persistence.Sqlite;

internal sealed class BearerGrantsMap(SqliteWriteContext db)
{
    internal sealed class GrantRow
    {
        internal string? Parent { get; init; }
        internal string? Version { get; init; }
        internal string? Workflow { get; init; }
        internal string Id { get; init; } = null!;
        internal long Expires { get; init; }
        internal bool Issue { get; init; }
        internal string Scopes { get; init; } = null!;
        internal int Remaining { get; init; }
        internal bool Revoked { get; init; }
        internal int Depth { get; init; }
        internal bool ApproveCustomBrain { get; init; }
        internal string Environment { get; init; } = null!;
    }

    internal List<GrantRow> ActiveGrant(string id) =>
        db.Query<GrantRow>(
            """
            SELECT id,parent,expires,issue,scopes,version,remaining,revoked,depth,
                   workflow,environment, id IN (SELECT approved FROM custom_brain_grants) AS
                ApproveCustomBrain FROM bearer_grants LEFT JOIN command_grants ON grant_id=id
                WHERE id=@id
            """,
            new { id });

    internal List<GrantRow> CommandParent(
        string version,
        string environment,
        string revision,
        long expires) =>
        db.Query<GrantRow>(
            """
            SELECT id,parent,expires,issue,scopes,version,remaining,revoked,depth,
                   workflow,environment, id IN (SELECT approved FROM custom_brain_grants) AS
                ApproveCustomBrain FROM bearer_grants LEFT JOIN command_grants ON grant_id=id
                WHERE workflow=@version AND environment=@environment AND revision=@revision AND
                revoked=0 AND expires>@expires
            """,
            new { version, environment, revision, expires });

    internal List<GrantRow> ManageGrant(string? caller, string? target) =>
        db.Query<GrantRow>(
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
            new { caller, target });

    internal List<GrantRow> ManageGrantId(string? caller) =>
        db.Query<GrantRow>(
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
            new { caller });

    internal object? ReadAuthenticateGrant(byte[] digest, long expires) =>
        db.Scalar(
            """
            SELECT id FROM bearer_grants WHERE digest=@digest AND revoked=0 AND expires>@expires
            """,
            new { digest, expires });

    internal long? ReadGrantCurrent(string id, long expires) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM bearer_grants WHERE id=@id AND revoked=0 AND expires>@expires
            """,
            new { id, expires });

    internal int InsertStoreGrant(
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

    internal int UpdateChargeGrant(string grantId) =>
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
            new { grantId });

    internal int UpdateManageGrant(string? target) =>
        db.Execute(
            """
            WITH RECURSIVE tree(id) AS (
              SELECT id FROM bearer_grants WHERE id=@target OR (@target IS NULL AND parent IS
                NULL)
              UNION ALL SELECT g.id FROM bearer_grants g JOIN tree t ON g.parent=t.id
            )UPDATE bearer_grants SET revoked=1 WHERE id IN tree
            """,
            new { target });
}
