using Orux.Core;
using static Orux.Application.Ledger.DiscoveryCycle;

namespace Orux.Application.BrainQueries;

internal sealed record EffortForQuery(string Run)
    : IQuery<string?>;

internal sealed class EffortForHandler(
    BrainTables brainTables,
    LedgerStorage writer,
    LedgerAccounting accounting)
    : IQueryHandler<EffortForQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(EffortForQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
        {
            if (brainTables.BrainInbox.ReadEffortFor(run) is not string id || !IsDiscovery(id))
                return Result<string?>.Success(null);
            Usage usage = accounting.UsageForRun(run, true);
            if (usage.Calls == 0)
                return Result<string?>.Success(null);
            return Result<string?>.Success($"Activation effort so far: requests={usage.Calls}, "
                + $"{usage.ReportedInput} input tokens, {usage.ReportedOutput} output tokens, "
                + $"{usage.Unsettled} unsettled requests.");
        }
    }
}
