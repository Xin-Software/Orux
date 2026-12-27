namespace Orux.Core.Storage;

/// <summary>Defines storage operations for checkouts.</summary>
public abstract class CheckoutsMap
{
    /// <summary>Checks for matching holder records in checkouts.</summary>
    public abstract long? HasHolder(string root);
    /// <summary>Returns initialize checkouts for checkouts.</summary>
    public abstract List<string> InitializeCheckouts();
    /// <summary>Reads checkouts data for blocking run.</summary>
    public abstract object? ReadBlockingRun(string owner, string session);
    /// <summary>Inserts checkouts data for request.</summary>
    public abstract int InsertRequest(string resource);
    /// <summary>Updates checkouts data for acquire.</summary>
    public abstract int UpdateAcquire(string root, string request);
    /// <summary>Updates checkouts data for release.</summary>
    public abstract int UpdateRelease(string root);
    /// <summary>Updates checkouts data for release child.</summary>
    public abstract int UpdateReleaseChild(string key, string root);
}
