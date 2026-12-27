namespace Orux.Domain;

/// <summary>Identifies a pinned conversation objective for an active event.</summary>
public sealed record ConversationFocus(string Event, string Id, string Objective, string? Run)
{
    /// <summary>Checks explicit objectives before replacing the default excerpt.</summary>
    public static bool Valid(string objective) =>
        objective.Length <= 256 && !string.IsNullOrWhiteSpace(objective)
        && !objective.Contains('\0');
}
