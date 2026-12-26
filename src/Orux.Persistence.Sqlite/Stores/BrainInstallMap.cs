namespace Orux.Persistence.Sqlite;

internal sealed class SqliteBrainInstallMap(SqliteWriteContext db) : BrainInstallMap
{
    internal override object? ReadReserveBrainSetup() =>
        db.Scalar("SELECT id FROM brain_install");

    internal override int DeleteConfigureBrain() =>
        db.Execute("DELETE FROM brain_install");

    internal override int InsertReserveBrainSetup() =>
        db.Execute("INSERT OR IGNORE INTO brain_install(id) VALUES(1)");
}
