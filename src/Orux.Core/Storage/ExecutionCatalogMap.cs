namespace Orux.Core.Storage;

internal abstract class ExecutionCatalogMap
{
    internal abstract object? ReadRecordEnvironments();
    internal abstract int InsertRecordEnvironments(string? resources);
}
