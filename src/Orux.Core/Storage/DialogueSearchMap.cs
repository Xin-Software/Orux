namespace Orux.Core.Storage;

/// <summary>Defines storage operations for dialogue search.</summary>
public abstract class DialogueSearchMap
{
    /// <summary>Returns dialogue seeds for dialogue search.</summary>
    public abstract List<DialogueTurnsMap.ExchangeRow> DialogueSeeds(
        string thread,
        string? route,
        string phrase,
        int limit);
}
