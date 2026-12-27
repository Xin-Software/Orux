namespace Orux.Domain;

/// <summary>Tracks a note revision even after the owner removes its content.</summary>
public sealed record MemoryNote(string Run, long Revision, bool Visible)
{
    /// <summary>Checks the note before the application inspects protected values.</summary>
    public static bool Valid(string text) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= 2048 && !text.Contains('\0');

    /// <summary>Accepts an edit only against the current revision.</summary>
    public MemoryNote? Edit(long expected, string text) =>
        expected == Revision && Valid(text)
            ? new(Run, Revision + 1, true) { Text = text } : null;

    /// <summary>Prevents stale writes from recreating forgotten content.</summary>
    public MemoryNote? Forget(long expected) =>
        Visible && expected == Revision ? new(Run, Revision + 1, false) : null;

    /// <summary>Gets the replacement text for a pending edit.</summary>
    public string? Text { get; private init; }
}
