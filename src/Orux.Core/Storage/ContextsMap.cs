namespace Orux.Core.Storage;

/// <summary>Defines storage operations for contexts.</summary>
public abstract class ContextsMap
{
    /// <summary>Gets error by identifier.</summary>
    public abstract object? GetErrorById(string run);
    /// <summary>Gets parent by identifier.</summary>
    public abstract object? GetParentById(string source);
    /// <summary>Checks for matching identifier records in contexts.</summary>
    public abstract long? HasId(string run);
    /// <summary>Reads contexts data for stage checkpoint.</summary>
    public abstract long? ReadStageCheckpoint(string run);
    /// <summary>Inserts contexts data for acquire context.</summary>
    public abstract int InsertAcquireContext(string id);
    /// <summary>Inserts contexts data for derive.</summary>
    public abstract int InsertDerive(string id, string parent);
    /// <summary>Updates contexts data for declare.</summary>
    public abstract int UpdateDeclare(string run, string? error);
    /// <summary>Updates contexts data for derive.</summary>
    public abstract int UpdateDerive(string id);
}
