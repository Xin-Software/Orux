using Orux.Core;

namespace Orux.Application.Accounting;

internal sealed class AccountingReader(
    IBrainReader brainData,
    IUsageReader usageData,
    ExecutionLimits limits,
    TimeProvider clock)
{
    internal ExecutionLimits Limits => limits;
    // Count reservations including interrupted calls. A replayed settlement never adds a charge.
    internal long RecentDiscoveryRequests() =>
        (long)usageData.ReadRecentDiscoveryRequests(
                                DateTimeOffset.UtcNow.AddHours(-1).ToString("O"))!;

    internal HeldWork HeldWork() => new(
        usageData.ReadHeldWork(),
        brainData.ReadHeldWorkCount(),
        brainData.ReadHeldWork());

    internal long Period() => Balance.CurrentPeriod(clock.GetUtcNow(), usageData.LatestPeriod());

    internal Balance ReadBalance(long period) =>
        usageData.ReadBalance(period);

    internal Usage UsageForRun(
        string run,
        bool inclusive = false) => usageData.UsageForRun(
            run,
            inclusive);
}
