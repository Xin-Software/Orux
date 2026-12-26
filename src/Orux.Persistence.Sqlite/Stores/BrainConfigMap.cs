namespace Orux.Persistence.Sqlite;

internal sealed class SqliteBrainConfigMap(SqliteWriteContext db) : BrainConfigMap
{
    internal override object? ReadConfig() =>
        db.Scalar("SELECT document FROM brain_config");

    internal override int InsertStoreBrain(string document) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO brain_config(id,document) VALUES(1,@document)
            """,
            new { document });
}
