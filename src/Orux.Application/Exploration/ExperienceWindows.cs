namespace Orux.Application.Exploration;

internal static class ExperienceWindows
{
    internal const int MaximumTurns = 24;
    internal const string Prefix = "window:";

    internal const int Frequency = 8;

    internal static bool KnowledgeOnly =>
        Environment.GetEnvironmentVariable("ORUX_EXPERIMENT_MEMORY") == "knowledge";

    internal static bool Compact =>
        Environment.GetEnvironmentVariable("ORUX_EXPERIMENT_MEMORY") == "compact";

    internal static string? IndexPolicy =>
        Environment.GetEnvironmentVariable("ORUX_EXPERIMENT_INDEX");

    internal static object View(
        string item,
        string origin,
        List<ExperienceProjection> rows,
        IGraphReader graph)
    {
        if (!rows.Any(r => r.Event == origin))
            throw new ApiError(409, "experience_unavailable");
        string text = string.Join(" ", rows.Select(r => Clip(r.Message, 120)));
        return new
        {
            stage = "discovery",
            itemId = item,
            origin,
            reason = "experience",
            window = rows.Select(r => new
            {
                id = $"m{r.Seq}",
                eventId = r.Event,
                message = Clip(r.Message, 1024),
                reply = Clip(r.Reply, 512),
                toolEvidence = Clip(r.Tools, 1024),
            }),
            knowledge = GraphDirectory.Starters(graph, text, rows.Max(r => r.Seq)),
            retrieval = new
            {
                calls = rows.Sum(r => r.Searches),
                empty = rows.Sum(r => r.EmptySearches),
                repeated = rows.Where(r => r.Searches > 1).Select(r => r.Event),
            },
            eligibleForReplacement = GraphDirectory.Eligible(graph, rows),
        };
    }

    private static string Clip(string? value, int length) =>
        value == null ? "" : string.Concat(value.EnumerateRunes().Take(length));
}
