namespace Orux.Persistence.Sqlite;

[LedgerTable("GrantAudit")]
internal sealed partial class SqliteGrantStore
{
    public int InsertAudit(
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
