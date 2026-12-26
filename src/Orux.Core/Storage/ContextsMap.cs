namespace Orux.Core.Storage;

internal abstract class ContextsMap
{
    internal abstract object? GetErrorById(string run);
    internal abstract object? GetParentById(string source);
    internal abstract long? HasId(string run);
    internal abstract long? ReadStageCheckpoint(string run);
    internal abstract int InsertAcquireContext(string id);
    internal abstract int InsertDerive(string id, string parent);
    internal abstract int UpdateDeclare(string run, string? error);
    internal abstract int UpdateDerive(string id);
}
