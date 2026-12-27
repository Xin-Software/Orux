using System.Text.Json;

namespace Orux.Persistence.Sqlite;

[LedgerTable("DiscoveryConfig")]
internal sealed partial class SqliteDiscoveryStore
{
    public DiscoveryPolicy? LoadPolicy() =>
        db.Query<PolicyRow>("SELECT hourly, intake, paused FROM discovery_config")
            .Select(row => new DiscoveryPolicy(row.Hourly, row.Intake, row.Paused != 0))
            .SingleOrDefault();

    private sealed record PolicyRow(long Hourly, string Intake, long Paused);

    public long? DiscoveryLimit(string root) =>
        db.Scalar<long?>(
            """
            SELECT hourly FROM discovery_config
            WHERE EXISTS(SELECT 1 FROM brain_origins WHERE run=@root AND discovery_item IS NOT NULL)
            """,
            new { root });

    public BrainRevision? ReadDiscoveryRevision() =>
        db.Scalar("SELECT revision FROM discovery_config") is string json
            ? JsonSerializer.Deserialize<BrainRevision>(json) : null;

    public long? OverflowCount() =>
        db.Scalar<long?>("SELECT overflow FROM discovery_config");

    public long? AvailableHourlyLimit() =>
        db.Scalar<long?>(
            """
            SELECT hourly FROM discovery_config WHERE paused=0 AND NOT EXISTS(
                SELECT 1 FROM brain_inbox WHERE state IN ('queued','running')
                AND operating_held=0)
            """);

    public bool IsConfigured() =>
        db.Scalar<long?>("SELECT 1 FROM discovery_config") != null;

    private int InsertSaveDiscovery(
        string revision,
        long hourly,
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

    public void PinRevision(string revision) =>
        db.Execute("UPDATE discovery_config SET revision=@revision", new { revision });

    public bool ChangePolicy(DiscoveryPolicy policy) =>
        db.Execute(
            "UPDATE discovery_config SET hourly=@Hourly,intake=@Intake,paused=@Paused",
            policy) == 1;

    public void CountOverflow() =>
        db.Execute("UPDATE discovery_config SET overflow=overflow+1");

    public int Save(BrainRevision revision, DiscoveryPolicy policy) =>
        InsertSaveDiscovery(
            JsonSerializer.Serialize(revision),
            policy.Hourly,
            policy.Intake,
            policy.Paused ? 1 : 0);
}
