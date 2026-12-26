using System.Text.Json;
using Orux.Core;
using ConfigRecord = Orux.Persistence.Sqlite.BrainConfiguration.BrainConfig;

namespace Orux.Persistence.Sqlite;

internal sealed class BrainStore(SqliteWriteContext db)
{
    internal BrainInstallMap BrainInstall { get; } = new(db);
    internal BrainConfigMap BrainConfig { get; } = new(db);
    internal BrainPermitsMap BrainPermits { get; } = new(db);
    internal BrainInboxMap BrainInbox { get; } = new(db);
    internal BrainOriginsMap BrainOrigins { get; } = new(db);

    internal ConfigRecord? Config() =>
        BrainConfig.ReadConfig() is string json
            ? JsonSerializer.Deserialize<ConfigRecord>(json) : null;

    internal ConfigRecord RequireBrain() =>
        Config() ?? throw new ApiError(409, "brain_not_configured");

    internal int StoreBrain(ConfigRecord config) => BrainConfig.InsertStoreBrain(
        JsonSerializer.Serialize(config));
}
