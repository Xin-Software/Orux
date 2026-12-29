using static Orux.Application.Ledger.MemoryRecallIndex;

namespace Orux.Application.Ledger;

public sealed partial class EffortHistory
{
    internal sealed record PriorWork(string Event, string Text);

    internal object[] SearchTasks(BrainReceipt item, string query)
    {
        object[] tasks = TaskSamples(query, null);
        if (string.IsNullOrWhiteSpace(query))
            return tasks;
        object? comparison = writer.Queries.Get<ComparableEffortQuery, object?>(
            new ComparableEffortQuery(item, query, true, Compact: false)).Require();
        if (comparison == null)
            return tasks;
        return [.. tasks, new { comparableEffort = comparison }];
    }

    internal List<PriorWork> RecentWork(string current, string profile) =>
        writer.Brain.RecentWork(current, profile)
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

    List<PriorWork> IEffortHistoryProjection.RecentWork(string current, string profile) =>
        RecentWork(current, profile);
}
