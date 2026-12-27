namespace Orux.Core.Storage;

/// <summary>Defines storage operations for grant runs.</summary>
public abstract class GrantRunsMap
{
    /// <summary>Reads grant runs data for run grant current.</summary>
    public abstract object? ReadRunGrantCurrent(string run);
    /// <summary>Inserts grant runs data for admit calls.</summary>
    public abstract int InsertAdmitCalls(string run, string parent);
    /// <summary>Inserts grant runs data for bind grant.</summary>
    public abstract int InsertBindGrant(string run, string grantId);
}
