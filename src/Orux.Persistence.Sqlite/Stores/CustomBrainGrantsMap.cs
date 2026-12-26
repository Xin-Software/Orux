namespace Orux.Persistence.Sqlite;

internal sealed class SqliteCustomBrainGrantsMap(SqliteWriteContext db) : CustomBrainGrantsMap
{
    internal override int InsertCreateGrant(string approved) =>
        db.Execute(
            "INSERT INTO custom_brain_grants(approved) VALUES(@approved)",
            new { approved });
}
