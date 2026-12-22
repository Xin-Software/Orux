namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // A source event can contain several commands. Never infer use from a presentation.
    internal sealed record ExperienceSummary(
        int Experiences,
        long Commands,
        double? CommandSuccessRate,
        double MeanInputTokens,
        double MeanOutputTokens,
        double? TokenVariation,
        double MeanSeconds,
        double? TimeVariation
    );

    private static ExperienceSummary? SummariseExperience(Effort[] samples)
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
            Variation(samples.Select(e => e.ElapsedSeconds).ToArray())
        );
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

    private ExperienceSummary? CitedHistory(Reminder cue, string? origin, string profile)
    {
        const string query = """
            SELECT DISTINCT b.event,b.seq FROM learned_documents l
            JOIN json_each(l.evidence) j JOIN brain_inbox b ON b.event=j.value
            JOIN runs r ON r.id=b.run LEFT JOIN session_environments s ON s.session=r.session
            WHERE l.id=$0 AND l.revision=$1 AND b.seq<(SELECT seq FROM brain_inbox WHERE event=$2)
              AND b.state='handled' AND instr(b.event,' ')=0
              AND coalesce(substr(s.environment,2),'none')=$3
            ORDER BY b.seq DESC LIMIT 24
            """;
        return SummariseExperience(
            writer.Rows(query, r => r.GetString(0), cue.Id, cue.Revision, origin, profile)
                .Select(id => ExperienceEffort(id))
                .Where(HasMeasuredWork)
                .ToArray()
        );
    }

    private static bool HasMeasuredWork(Effort e) =>
        e.WorkComplete && e.InputTokens + e.OutputTokens > 0;
}
