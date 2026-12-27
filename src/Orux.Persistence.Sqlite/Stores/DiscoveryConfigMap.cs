using System.Text.Json;

namespace Orux.Persistence.Sqlite;

[LedgerTable("DiscoveryConfig")]
internal sealed partial class SqliteDiscoveryStore
{
    public object? ReadAgentIntake() =>
        db.Scalar("SELECT intake FROM discovery_config");

    public object? ReadCheckDiscoveryBudget(string root) =>
        db.Scalar(
            """
            SELECT hourly FROM discovery_config
            WHERE EXISTS(SELECT 1 FROM brain_origins WHERE run=@root AND discovery_item IS NOT NULL)
            """,
            new { root });

    public BrainRevision? ReadDiscoveryRevision() =>
        db.Scalar("SELECT revision FROM discovery_config") is string json
            ? JsonSerializer.Deserialize<BrainRevision>(json) : null;

    public object? ReadDiscoveryStatus() =>
        db.Scalar("SELECT overflow FROM discovery_config");

    public object? ReadDiscoveryStatusPaused() =>
        db.Scalar("SELECT paused FROM discovery_config");

    public object? ReadHourlyLimit() =>
        db.Scalar(
            """
            SELECT hourly FROM discovery_config WHERE paused=0 AND NOT EXISTS(
                SELECT 1 FROM brain_inbox WHERE state IN ('queued','running')
                AND operating_held=0)
            """);

    public long? ReadOfferReduction() =>
        db.Scalar<long?>("SELECT 1 FROM discovery_config");

    public long? ReadSaveDiscovery() =>
        db.Scalar<long?>("SELECT hourly FROM discovery_config");

    private int InsertSaveDiscovery(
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

    public int UpdateAvailableSession(string revision) =>
        db.Execute("UPDATE discovery_config SET revision=@revision", new { revision });

    public int UpdateConfigureDiscovery(long hourly) =>
        db.Execute("UPDATE discovery_config SET hourly=@hourly", new { hourly });

    public int UpdateConfigureDiscoveryHourly() =>
        db.Execute("UPDATE discovery_config SET hourly=-1");

    public int UpdateConfigureDiscoveryIntake(string action) =>
        db.Execute("UPDATE discovery_config SET intake=@action", new { action });

    public int UpdateConfigureDiscoveryPaused(int paused) =>
        db.Execute("UPDATE discovery_config SET paused=@paused", new { paused });

    public int UpdateOfferDiscovery() =>
        db.Execute("UPDATE discovery_config SET overflow=overflow+1");

    public int Save(BrainRevision revision, DiscoveryPolicy policy) =>
        InsertSaveDiscovery(
            JsonSerializer.Serialize(revision),
            policy.Hourly,
            policy.Intake,
            policy.Paused ? 1 : 0);
}
