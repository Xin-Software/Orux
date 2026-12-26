namespace Orux.Core.Storage;

internal abstract class RelationshipChangesMap
{
    internal abstract object? CountItem(string item);
    internal abstract int InsertChangeLink(
        string item,
        long newer,
        long older,
        string previous,
        string kind,
        string? run);
}
