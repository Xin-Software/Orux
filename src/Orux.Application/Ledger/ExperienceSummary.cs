using static Orux.Application.Ledger.MemoryRecallIndex;
namespace Orux.Application.Ledger;

public sealed partial class EffortHistory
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

    internal ExperienceSummary? CitedHistory(Reminder cue, string? origin, string profile)
    {
        return SummariseExperience(
            writer.Document.LearnedDocuments.CitedHistory(cue.Id, cue.Revision, origin, profile)
                .Select(r => r.Event).ToList()
                .Select(id => ExperienceEffort(id))
                .Where(HasMeasuredWork)
                .ToArray());
    }

    internal static bool HasMeasuredWork(Effort e) =>
        e.WorkComplete && e.InputTokens + e.OutputTokens > 0;
}
