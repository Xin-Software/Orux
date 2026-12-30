using static Orux.Application.Learning.EffortComparison;
using static Orux.Application.Exploration.DiscoveryEvents;

namespace Orux.Application.Learning.Queries;

/// <summary>Requests comparable effort data.</summary>
public sealed record ComparableEffortQuery(
    BrainReceipt Item,
    string Query,
    bool Search,
    bool Compact)
    : IQuery<object?>;

internal sealed class ComparableEffortHandler(ComparableEffortReader reader)
    : ISyncQueryHandler<ComparableEffortQuery, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(ComparableEffortQuery message, CancellationToken cancellation)
        => Result<object?>.Success(reader.Read(message));
}

internal sealed class ComparableEffortReader(
    IDiscoveryReader discoveryReader,
    ActivationReader activationReader,
    IBrainReader brainReader,
    EffortHistoryReader ledger)
{
    internal object? Read(ComparableEffortQuery message)
    {
        BrainReceipt item = message.Item;
        if (!ledger.CanCompareEffort(
            item) || brainReader.RequireBrain().Settings.RecallLimit <= 0)
            return null;
        if (message.Compact
            && activationReader.Read(new ActivationQuery(item.RunId!)).Item3)
            return null;
        HashSet<string> terms = EffortTerms(message.Query);
        if (terms.Count == 0)
            return null;
        bool discovery = IsDiscovery(item.EventId);
        string? origin = discovery ? discoveryReader.ReadDiscoveryOrigin(
            DiscoveryItem(item.EventId)) : item.EventId;
        if (origin == null)
            return null;
        string profile = discovery
            ? discoveryReader.ReadOriginProfile(item.RunId!) ?? "none"
                : brainReader.ReadCommandProfile(item.RunId!) ?? "none";
        Effort[] samples = ledger.RecentWork(origin, profile)
            .Select(w => new { w.Event, Score = Similarity(terms, w.Text, message.Search) })
            .Where(w => w.Score > 0)
            .OrderByDescending(w => w.Score)
            .Take(24)
            .Select(w => ledger.ExperienceEffort(w.Event))
            .Where(HasMeasuredWork)
            .ToArray();
        if (samples.Length == 0)
            return null;
        return message.Compact ? SummariseExperience(samples) : DescribeEffort(samples);
    }
}
