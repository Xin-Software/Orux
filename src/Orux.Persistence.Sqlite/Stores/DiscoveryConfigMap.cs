namespace Orux.Persistence.Sqlite;

internal sealed class DiscoveryConfigMap(SqliteWriteContext db)
{
    internal object? ReadAgentIntake() =>
        db.Scalar("SELECT intake FROM discovery_config");

    internal object? ReadCheckDiscoveryBudget(string root) =>
        db.Scalar(
            """
            SELECT hourly FROM discovery_config
            WHERE EXISTS(SELECT 1 FROM brain_origins WHERE run=@root AND discovery_item IS NOT NULL)
            """,
            new { root });

    internal object? ReadDiscoveryRevision() =>
        db.Scalar("SELECT revision FROM discovery_config");

    internal object? ReadDiscoveryStatus() =>
        db.Scalar("SELECT overflow FROM discovery_config");

    internal object? ReadDiscoveryStatusPaused() =>
        db.Scalar("SELECT paused FROM discovery_config");

    internal object? ReadNextDiscovery() =>
        db.Scalar(
            """
            SELECT hourly FROM discovery_config WHERE paused=0 AND NOT EXISTS(
                SELECT 1 FROM brain_inbox WHERE state IN ('queued','running')
                AND operating_held=0)
            """);

    internal long? ReadOfferReduction() =>
        db.Scalar<long?>("SELECT 1 FROM discovery_config");

    internal object? ReadSaveDiscovery() =>
        db.Scalar("SELECT hourly FROM discovery_config");

    internal int InsertSaveDiscovery(string revision, object hourly, string? intake, int paused) =>
        db.Execute(
            """
            INSERT INTO discovery_config(singleton,revision,paused,hourly,intake)
            VALUES(1,@revision,@paused,@hourly,coalesce(@intake,'automatic'))
            ON CONFLICT(singleton) DO UPDATE SET
                revision=excluded.revision,paused=excluded.paused,hourly=excluded.hourly,
                intake=coalesce(@intake,discovery_config.intake)
            """,
            new { revision, hourly, intake, paused });

    internal int UpdateAvailableSession(string revision) =>
        db.Execute("UPDATE discovery_config SET revision=@revision", new { revision });

    internal int UpdateConfigureDiscovery(long hourly) =>
        db.Execute("UPDATE discovery_config SET hourly=@hourly", new { hourly });

    internal int UpdateConfigureDiscoveryHourly() =>
        db.Execute("UPDATE discovery_config SET hourly=-1");

    internal int UpdateConfigureDiscoveryIntake(string action) =>
        db.Execute("UPDATE discovery_config SET intake=@action", new { action });

    internal int UpdateConfigureDiscoveryPaused(int paused) =>
        db.Execute("UPDATE discovery_config SET paused=@paused", new { paused });

    internal int UpdateOfferDiscovery() =>
        db.Execute("UPDATE discovery_config SET overflow=overflow+1");
}
