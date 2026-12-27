namespace Orux.Persistence.Sqlite;

internal sealed class SqliteGrantAuditMap(SqliteWriteContext db) : GrantAuditMap
{
    public override int InsertAudit(
        string created,
        string? caller,
        string operation,
        string? target) =>
        db.Execute(
            """
            INSERT INTO grant_audit(created, caller, operation, target) VALUES(@created,@caller,
                @operation,@target)
            """,
            new { created, caller, operation, target });
}
