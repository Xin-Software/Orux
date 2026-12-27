namespace Orux.Persistence.Sqlite;

[LedgerTable("CustomBrainGrants")]
internal sealed partial class SqliteGrantStore
{
    public void ApproveCustomBrain(string approved) =>
        db.Execute(
            "INSERT INTO custom_brain_grants(approved) VALUES(@approved)",
            new { approved });
}
