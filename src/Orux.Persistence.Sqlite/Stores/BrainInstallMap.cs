namespace Orux.Persistence.Sqlite;

[LedgerTable("BrainInstall")]
internal sealed partial class SqliteBrainStore
{
    public string? ReadReserveBrainSetup() =>
        db.Scalar<string>("SELECT id FROM brain_install");

    public void FinishSetup() =>
        db.Execute("DELETE FROM brain_install");

    public void ReserveSetup() =>
        db.Execute("INSERT OR IGNORE INTO brain_install(id) VALUES(1)");
}
