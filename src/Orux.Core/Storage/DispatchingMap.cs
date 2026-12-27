namespace Orux.Core.Storage;

/// <summary>Defines storage operations for dispatching.</summary>
public abstract class DispatchingMap
{
    /// <summary>Deletes dispatching data for release.</summary>
    public abstract int DeleteRelease(string run);
    /// <summary>Inserts dispatching data for claim.</summary>
    public abstract int InsertClaim(string run);
}
