namespace Orux.Core.Storage;

internal abstract class ResourceScopesMap
{
    internal abstract object? ReadScope(string run, string block);
    internal abstract int InsertSaveScope(string run, string block, string grants);
}
