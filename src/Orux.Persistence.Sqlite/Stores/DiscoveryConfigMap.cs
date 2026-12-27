namespace Orux.Persistence.Sqlite;

internal sealed class SqliteDiscoveryConfigMap(SqliteWriteContext db) : DiscoveryConfigMap
{
    public override object? ReadAgentIntake() =>
        db.Scalar("SELECT intake FROM discovery_config");

    public override object? ReadCheckDiscoveryBudget(string root) =>
        db.Scalar(
            """
            SELECT hourly FROM discovery_config
            WHERE EXISTS(SELECT 1 FROM brain_origins WHERE run=@root AND discovery_item IS NOT NULL)
            """,
            new { root });

    public override object? ReadDiscoveryRevision() =>
        db.Scalar("SELECT revision FROM discovery_config");

    public override object? ReadDiscoveryStatus() =>
        db.Scalar("SELECT overflow FROM discovery_config");

    public override object? ReadDiscoveryStatusPaused() =>
        db.Scalar("SELECT paused FROM discovery_config");

    public override object? ReadNextDiscovery() =>
        db.Scalar(
            """
            SELECT hourly FROM discovery_config WHERE paused=0 AND NOT EXISTS(
                SELECT 1 FROM brain_inbox WHERE state IN ('queued','running')
                AND operating_held=0)
            """);

    public override long? ReadOfferReduction() =>
        db.Scalar<long?>("SELECT 1 FROM discovery_config");

    public override object? ReadSaveDiscovery() =>
        db.Scalar("SELECT hourly FROM discovery_config");

    public override int InsertSaveDiscovery(
        string revision,
        object hourly,
        string? intake,
        int paused) =>
        db.Execute(
            """
            INSERT INTO discovery_config(singleton,revision,paused,hourly,intake)
            VALUES(1,@revision,@paused,@hourly,coalesce(@intake,'automatic'))
            ON CONFLICT(singleton) DO UPDATE SET
                revision=excluded.revision,paused=excluded.paused,hourly=excluded.hourly,
                intake=coalesce(@intake,discovery_config.intake)
            """,
            new { revision, hourly, intake, paused });

    public override int UpdateAvailableSession(string revision) =>
        db.Execute("UPDATE discovery_config SET revision=@revision", new { revision });

    public override int UpdateConfigureDiscovery(long hourly) =>
        db.Execute("UPDATE discovery_config SET hourly=@hourly", new { hourly });

    public override int UpdateConfigureDiscoveryHourly() =>
        db.Execute("UPDATE discovery_config SET hourly=-1");

    public override int UpdateConfigureDiscoveryIntake(string action) =>
        db.Execute("UPDATE discovery_config SET intake=@action", new { action });

    public override int UpdateConfigureDiscoveryPaused(int paused) =>
        db.Execute("UPDATE discovery_config SET paused=@paused", new { paused });

    public override int UpdateOfferDiscovery() =>
        db.Execute("UPDATE discovery_config SET overflow=overflow+1");
}
