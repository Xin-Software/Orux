namespace Orux.Persistence.Sqlite;

[LedgerTable("BrainInstall")]
internal sealed partial class SqliteBrainStore
{
    public object? ReadReserveBrainSetup() =>
        db.Scalar("SELECT id FROM brain_install");

    public int DeleteConfigureBrain() =>
        db.Execute("DELETE FROM brain_install");

    public int InsertReserveBrainSetup() =>
        db.Execute("INSERT OR IGNORE INTO brain_install(id) VALUES(1)");
}
