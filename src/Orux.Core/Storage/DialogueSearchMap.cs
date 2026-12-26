namespace Orux.Core.Storage;

internal abstract class DialogueSearchMap
{
    internal abstract List<DialogueTurnsMap.ExchangeRow> DialogueSeeds(
        string thread,
        string? route,
        string phrase,
        int limit);
}
