namespace Orux.Persistence.Sqlite;

internal sealed class BrainInstallMap(SqliteWriteContext db)
{
    internal object? ReadReserveBrainSetup() =>
        db.Scalar("SELECT id FROM brain_install");

    internal int DeleteConfigureBrain() =>
        db.Execute("DELETE FROM brain_install");

    internal int InsertReserveBrainSetup() =>
        db.Execute("INSERT OR IGNORE INTO brain_install(id) VALUES(1)");
}
