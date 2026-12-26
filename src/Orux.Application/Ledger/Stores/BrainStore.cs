using System.Text.Json;
using Orux.Core;
using ConfigRecord = Orux.Application.Ledger.BrainConfiguration.BrainConfig;

namespace Orux.Application.Ledger;

internal sealed class BrainStore(LedgerSession db)
{
    internal BrainInstallMap BrainInstall => db.Storage.Brain.BrainInstall;
    internal BrainConfigMap BrainConfig => db.Storage.Brain.BrainConfig;
    internal BrainPermitsMap BrainPermits => db.Storage.Brain.BrainPermits;
    internal BrainInboxMap BrainInbox => db.Storage.Brain.BrainInbox;
    internal BrainOriginsMap BrainOrigins => db.Storage.Brain.BrainOrigins;

    internal ConfigRecord? Config() =>
        BrainConfig.ReadConfig() is string json
            ? JsonSerializer.Deserialize<ConfigRecord>(json) : null;

    internal ConfigRecord RequireBrain() =>
        Config() ?? throw new ApiError(409, "brain_not_configured");

    internal int StoreBrain(ConfigRecord config) => BrainConfig.InsertStoreBrain(
        JsonSerializer.Serialize(config));
}
