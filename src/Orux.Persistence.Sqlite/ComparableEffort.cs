using static Orux.Persistence.Sqlite.EffortHistory;
using Orux.Application;
using Orux.Core;
using static Orux.Persistence.Sqlite.DiscoveryCycle;
using static Orux.Persistence.Sqlite.MemoryRecallIndex;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EffortHistory
{
    internal sealed record PriorWork(string Event, string Text);

    internal object[] SearchTasks(BrainReceipt item, string query)
    {
        object[] tasks = TaskSamples(query, null);
        if (string.IsNullOrWhiteSpace(query))
            return tasks;
        object? comparison = writer.Queries.Get<ComparableEffortQuery, object?>(
            new ComparableEffortQuery(item, query, true, Compact: false)).Value;
        if (comparison == null)
            return tasks;
        return [.. tasks, new { comparableEffort = comparison }];
    }

    internal List<PriorWork> RecentWork(string current, string profile) =>
        writer.Brain.BrainInbox.RecentWork(current, profile)
            .Select(r => new PriorWork(r.Event, r.Message)).ToList();

    internal static readonly HashSet<string> EffortStopWords =
        ["the", "and", "for", "with", "this", "please"];

    internal static HashSet<string> EffortTerms(string text) => Words(text)
        .Where(w => w.Length > 2 && w.Any(char.IsLetter))
        .Where(w => !EffortStopWords.Contains(w))
        .Take(96).ToHashSet(StringComparer.Ordinal);

    internal static double Similarity(HashSet<string> query, string message, bool search)
    {
        HashSet<string> terms = EffortTerms(message);
        int overlap = terms.Count(query.Contains);
        if (search && query.Count == 1)
            return overlap;
        if (overlap < 2 || overlap * 2 < Math.Min(query.Count, terms.Count))
            return 0;
        return 2.0 * overlap / (terms.Count + query.Count);
    }

    internal static object DescribeEffort(Effort[] samples)
    {
        static double? Median(IEnumerable<long> values)
        {
            long[] sorted = values.Order().ToArray();
            if (sorted.Length == 0)
                return null;
            int upper = sorted.Length / 2;
            return (sorted[upper] + (double)sorted[(sorted.Length - 1) / 2]) / 2;
        }

        static long Tokens(Effort e) => e.InputTokens + e.OutputTokens;
        Effort[] clean = samples.Where(e => e.Commands > 0 && e.NonzeroExits == 0).ToArray();
        Effort[] errors = samples.Where(e => e.NonzeroExits > 0).ToArray();
        return new
        {
            requests = samples.Length,
            historicalExpectation = SummariseExperience(samples),
            medianWorkTokens = Median(samples.Select(Tokens)),
            medianInputTokens = Median(samples.Select(e => e.InputTokens)),
            medianOutputTokens = Median(samples.Select(e => e.OutputTokens)),
            medianRequests = Median(samples.Select(e => e.Requests)),
            medianCommands = Median(samples.Select(e => e.Commands)),
            medianElapsedSeconds = Median(samples.Select(e => (long)Math.Round(e.ElapsedSeconds))),
            cleanCommandRuns = clean.Length,
            medianCleanTokens = Median(clean.Select(Tokens)),
            runsWithNonzeroExit = errors.Length,
            medianNonzeroTokens = Median(errors.Select(Tokens)),
        };
    }
}

internal sealed record ComparableEffortQuery(
    BrainReceipt Item,
    string Query,
    bool Search,
    bool Compact)
    : IQuery<object?>;

internal sealed class ComparableEffortHandler(
    SqliteWriteContext writer,
    EffortHistory ledger)
    : QueryHandler<ComparableEffortQuery, object?>
{
    /// <inheritdoc />
    protected override object? Execute(ComparableEffortQuery message)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
        {
            if (!ledger.CanCompareEffort(
                item) || writer.Brain.RequireBrain().Settings.RecallLimit <= 0)
                return null;
            if (message.Compact
                && writer.Queries.Get<
                    ActivationQuery,
                    (BrainReceipt Item, BrainSettings Settings, bool External)>(
                        new ActivationQuery(item.RunId!)).Value.Item3)
                return null;
            HashSet<string> terms = EffortTerms(message.Query);
            if (terms.Count == 0)
                return null;
            bool discovery = IsDiscovery(item.EventId);
            string? origin = discovery ? ledger.Discovery.DiscoveryOrigin(
                item.EventId) : item.EventId;
            if (origin == null)
                return null;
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
                return null;
            return message.Compact ? SummariseExperience(samples) : DescribeEffort(samples);
        }
    }
}
