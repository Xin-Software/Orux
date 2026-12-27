using static Orux.Application.Ledger.EffortHistory;
using static Orux.Application.Ledger.DiscoveryCycle;

namespace Orux.Application.LearningQueries;

/// <summary>Requests comparable effort data.</summary>
public sealed record ComparableEffortQuery(
    BrainReceipt Item,
    string Query,
    bool Search,
    bool Compact)
    : IQuery<object?>;

internal sealed class ComparableEffortHandler(
    ActivationReader activationReader,
    IBrainReader brainReader,
    ILedgerReader ledgerReader,
    EffortHistory ledger)
    : ISyncQueryHandler<ComparableEffortQuery, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(ComparableEffortQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        lock (ledgerReader.Sync)
        {
            if (!ledger.CanCompareEffort(
                item) || brainReader.RequireBrain().Settings.RecallLimit <= 0)
                return Result<object?>.Success(null);
            if (message.Compact
                && activationReader.Read(new ActivationQuery(item.RunId!)).Item3)
                return Result<object?>.Success(null);
            HashSet<string> terms = EffortTerms(message.Query);
            if (terms.Count == 0)
                return Result<object?>.Success(null);
            bool discovery = IsDiscovery(item.EventId);
            string? origin = discovery ? ledger.Discovery.DiscoveryOrigin(
                item.EventId) : item.EventId;
            if (origin == null)
                return Result<object?>.Success(null);
            string profile = discovery
                ? ledger.Memory.OriginProfile(item.RunId!)
                    : ledger.Profiles.CommandProfile(item.RunId!) ?? "none";
            Effort[] samples = ledger.RecentWork(origin, profile)
                .Select(w => new { w.Event, Score = Similarity(terms, w.Text, message.Search) })
                .Where(w => w.Score > 0)
                .OrderByDescending(w => w.Score)
                .Take(24)
                .Select(w => ledger.ExperienceEffort(w.Event))
                .Where(HasMeasuredWork)
                .ToArray();
            if (samples.Length == 0)
                return Result<object?>.Success(null);
            return Result<object?>.Success(
                message.Compact ? SummariseExperience(samples) : DescribeEffort(samples));
        }
    }
}
