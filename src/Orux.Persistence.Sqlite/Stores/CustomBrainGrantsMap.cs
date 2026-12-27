namespace Orux.Persistence.Sqlite;

[LedgerTable("CustomBrainGrants")]
internal sealed partial class SqliteGrantStore
{
    public int InsertCreateGrant(string approved) =>
        db.Execute(
            "INSERT INTO custom_brain_grants(approved) VALUES(@approved)",
            new { approved });
}
