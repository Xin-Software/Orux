using Orux.Core;
using static Orux.Persistence.Sqlite.DiscoveryCommands;
using static Orux.Persistence.Sqlite.MemoryQueries;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EffortQueries
{
    private sealed record PriorWork(string Event, string Text);

    private object[] SearchTasks(BrainReceipt item, string query)
    {
        object[] tasks = TaskSamples(query, null);
        if (string.IsNullOrWhiteSpace(query))
            return tasks;
        object? comparison = ComparableEffort(item, query, true);
        if (comparison == null)
            return tasks;
        return [.. tasks, new { comparableEffort = comparison }];
    }

    // Keep the sample bounded. Read the ledger at recall time so late receipts count once.
    internal object? ComparableEffort(
        BrainReceipt item,
        string query,
        bool search = false,
        bool compact = false)
    {
        lock (writer.Sync)
        {
            if (!CanCompareEffort(item) || writer.Brain.RequireBrain().Settings.RecallLimit <= 0)
                return null;
            if (compact && Activation.Activation(item.RunId!).Item3)
                return null;
            HashSet<string> terms = EffortTerms(query);
            if (terms.Count == 0)
                return null;
            bool discovery = IsDiscovery(item.EventId);
            string? origin = discovery ? Discovery.DiscoveryOrigin(item.EventId) : item.EventId;
            if (origin == null)
                return null;
            string profile = discovery
                ? Memory.OriginProfile(item.RunId!)
                    : Profiles.CommandProfile(item.RunId!) ?? "none";
            Effort[] samples = RecentWork(origin, profile)
                .Select(w => new { w.Event, Score = Similarity(terms, w.Text, search) })
                .Where(w => w.Score > 0)
                .OrderByDescending(w => w.Score)
                .Take(24)
                .Select(w => ExperienceEffort(w.Event))
                .Where(HasMeasuredWork)
                .ToArray();
            if (samples.Length == 0)
                return null;
            return compact ? SummariseExperience(samples) : DescribeEffort(samples);
        }
    }

    private List<PriorWork> RecentWork(string current, string profile) =>
        writer.Brain.BrainInbox.RecentWork(current, profile)
            .Select(r => new PriorWork(r.Event, r.Message)).ToList();

    internal static readonly HashSet<string> EffortStopWords =
        ["the", "and", "for", "with", "this", "please"];

    private static HashSet<string> EffortTerms(string text) => Words(text)
        .Where(w => w.Length > 2 && w.Any(char.IsLetter))
        .Where(w => !EffortStopWords.Contains(w))
        .Take(96).ToHashSet(StringComparer.Ordinal);

    private static double Similarity(HashSet<string> query, string message, bool search)
    {
        HashSet<string> terms = EffortTerms(message);
        int overlap = terms.Count(query.Contains);
        if (search && query.Count == 1)
            return overlap;
        if (overlap < 2 || overlap * 2 < Math.Min(query.Count, terms.Count))
            return 0;
        return 2.0 * overlap / (terms.Count + query.Count);
    }

    private static object DescribeEffort(Effort[] samples)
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
