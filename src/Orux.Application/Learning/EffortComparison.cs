using static Orux.Application.Recall.CueIndex;

namespace Orux.Application.Learning;

/// <summary>Compares prior work with a proposed task.</summary>
public static class EffortComparison
{
    // A source event can contain several commands. Never infer use from a presentation.
    /// <summary>Carries experience summary data.</summary>
    public sealed record ExperienceSummary(
        int Experiences,
        long Commands,
        double? CommandSuccessRate,
        double MeanInputTokens,
        double MeanOutputTokens,
        double? TokenVariation,
        double MeanSeconds,
        double? TimeVariation);

    internal static ExperienceSummary? SummariseExperience(Effort[] samples)
    {
        if (samples.Length == 0)
            return null;
        long commands = samples.Sum(e => e.Commands);
        long failures = samples.Sum(e => e.NonzeroExits);
        return new(
            samples.Length,
            commands,
            commands == 0 ? null : Math.Round((commands - failures) / (double)commands, 4),
            Math.Round(samples.Average(e => e.InputTokens), 1),
            Math.Round(samples.Average(e => e.OutputTokens), 1),
            Variation(samples.Select(e => (double)e.InputTokens + e.OutputTokens).ToArray()),
            Math.Round(samples.Average(e => e.ElapsedSeconds), 2),
            Variation(samples.Select(e => e.ElapsedSeconds).ToArray()));
    }

    // Sample standard deviation divided by the mean. One observation cannot show stability.
    internal static double? Variation(double[] values)
    {
        if (values.Length < 2)
            return null;
        double mean = values.Average();
        if (mean <= 0)
            return null;
        double squares = values.Sum(x => (x - mean) * (x - mean));
        return Math.Round(Math.Sqrt(squares / (values.Length - 1)) / mean, 4);
    }

    internal static bool HasMeasuredWork(Effort e) =>
        e.WorkComplete && e.InputTokens + e.OutputTokens > 0;

    internal sealed record PriorWork(string Event, string Text);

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
