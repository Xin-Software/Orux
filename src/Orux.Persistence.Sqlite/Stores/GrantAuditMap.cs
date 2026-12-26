namespace Orux.Persistence.Sqlite;

internal sealed class GrantAuditMap(SqliteWriteContext db)
{
    internal int InsertAudit(string created, string? caller, string operation, string? target) =>
        db.Execute(
            """
            INSERT INTO grant_audit(created, caller, operation, target) VALUES(@created,@caller,
                @operation,@target)
            """,
            new { created, caller, operation, target });
}
