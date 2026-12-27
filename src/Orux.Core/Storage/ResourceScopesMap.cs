namespace Orux.Core.Storage;

/// <summary>Defines storage operations for resource scopes.</summary>
public abstract class ResourceScopesMap
{
    /// <summary>Reads resource scopes data for scope.</summary>
    public abstract object? ReadScope(string run, string block);
    /// <summary>Inserts resource scopes data for save scope.</summary>
    public abstract int InsertSaveScope(string run, string block, string grants);
}
