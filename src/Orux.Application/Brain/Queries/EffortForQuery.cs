using static Orux.Application.Exploration.DiscoveryEvents;

namespace Orux.Application.Brain.Queries;

internal sealed record EffortForQuery(string Run)
    : IQuery<string?>;

internal sealed class EffortForHandler(
    IBrainReader brainReader,
    AccountingReader accounting)
    : ISyncQueryHandler<EffortForQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(EffortForQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (brainReader.ReadEffortFor(run) is not string id || !IsDiscovery(id))
            return Result<string?>.Success(null);
        Usage usage = accounting.UsageForRun(run, true);
        if (usage.Calls == 0)
            return Result<string?>.Success(null);
        return Result<string?>.Success($"Activation effort so far: requests={usage.Calls}, "
            + $"{usage.ReportedInput} input tokens, {usage.ReportedOutput} output tokens, "
            + $"{usage.Unsettled} unsettled requests.");
    }
}
