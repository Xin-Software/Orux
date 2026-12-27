namespace Orux.Core.Storage;

/// <summary>Defines storage operations for custom brain grants.</summary>
public abstract class CustomBrainGrantsMap
{
    /// <summary>Inserts custom brain grants data for create grant.</summary>
    public abstract int InsertCreateGrant(string approved);
}
