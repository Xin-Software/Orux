namespace Orux.Core.Storage;

/// <summary>Defines storage operations for session providers.</summary>
public abstract class SessionProvidersMap
{
    /// <summary>Reads session providers data for record resource.</summary>
    public abstract object? ReadRecordResource(string session, string resourceId);
    /// <summary>Inserts session providers data for record resource.</summary>
    public abstract int InsertRecordResource(string session, string provider, string revision);
}
