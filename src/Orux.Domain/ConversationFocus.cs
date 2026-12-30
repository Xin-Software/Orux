namespace Orux.Domain;

/// <summary>Identifies a pinned conversation objective for an active event.</summary>
public sealed record ConversationFocus(string Event, string Id, string Objective, string? Run)
{
    /// <summary>Checks explicit objectives before replacing the default excerpt.</summary>
    public static bool Valid(string objective) =>
        objective.Length <= 256 && !string.IsNullOrWhiteSpace(objective)
        && !objective.Contains('\0');

    /// <summary>Determines the next automatic reduction. Active subjects cannot retire.</summary>
    public static string? Reduce(string? level, bool allowRetirement) => level switch
    {
        "detailed" => "reduced",
        "reduced" => "condensed",
        "condensed" when allowRetirement => "retired",
        _ => null,
    };

    /// <summary>Checks the summary before replacing a retained representation.</summary>
    public static bool ValidRepresentation(string level, string summary)
    {
        if (level is not ("reduced" or "condensed" or "retired"))
            return false;
        return summary.Length <= 4096 && !summary.Contains('\0')
            && (level == "retired" || !string.IsNullOrWhiteSpace(summary));
    }

    /// <summary>Only a reduction may consume a nonempty prefix of the pending turns.</summary>
    public static bool AcceptsCheckpoint(
        string level, IReadOnlyList<string> pending, IReadOnlyList<string> events)
    {
        if (events.Count > 32 || events.Count > pending.Count)
            return false;
        if (events.Count < pending.Count && (level != "reduced" || events.Count == 0))
            return false;
        return pending.Take(events.Count).SequenceEqual(events);
    }
}
