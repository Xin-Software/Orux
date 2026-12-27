namespace Orux.Core.Storage;

/// <summary>Defines storage operations for graph cursor.</summary>
public abstract class GraphCursorMap
{
    /// <summary>Reads graph cursor data for index dialogue links.</summary>
    public abstract object? ReadIndexDialogueLinks();
    /// <summary>Updates graph cursor data for index dialogue links.</summary>
    public abstract int UpdateIndexDialogueLinks(long after);
}
