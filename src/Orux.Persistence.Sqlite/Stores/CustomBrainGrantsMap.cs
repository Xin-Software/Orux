namespace Orux.Persistence.Sqlite;

internal sealed class CustomBrainGrantsMap(SqliteWriteContext db)
{
    internal int InsertCreateGrant(string approved) =>
        db.Execute(
            "INSERT INTO custom_brain_grants(approved) VALUES(@approved)",
            new { approved });
}
