namespace Orux.Persistence.Sqlite;

internal sealed class BrainConfigMap(SqliteWriteContext db)
{
    internal object? ReadConfig() =>
        db.Scalar("SELECT document FROM brain_config");

    internal int InsertStoreBrain(string document) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO brain_config(id,document) VALUES(1,@document)
            """,
            new { document });
}
