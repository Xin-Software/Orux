namespace Orux.Core.Storage;

/// <summary>Defines storage operations for relationship changes.</summary>
public abstract class RelationshipChangesMap
{
    /// <summary>Counts item.</summary>
    public abstract object? CountItem(string item);
    /// <summary>Inserts relationship changes data for change link.</summary>
    public abstract int InsertChangeLink(
        string item,
        long newer,
        long older,
        string previous,
        string kind,
        string? run);
}
