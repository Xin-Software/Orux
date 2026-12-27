namespace Orux.Persistence.Sqlite;

internal sealed class SqliteBrainConfigMap(SqliteWriteContext db) : BrainConfigMap
{
    public override object? ReadConfig() =>
        db.Scalar("SELECT document FROM brain_config");

    public override int InsertStoreBrain(string document) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO brain_config(id,document) VALUES(1,@document)
            """,
            new { document });
}
