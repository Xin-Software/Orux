namespace Orux.Core.Storage;

internal abstract class ContextValuesMap
{
    internal sealed class CollectChangesRow
    {
        internal string? NewSchema { get; init; }
        internal string Name { get; init; } = null!;
        internal long Current { get; init; }
        internal bool Matches { get; init; }
    }

    internal abstract List<CollectChangesRow> CollectChanges(
        string source,
        string destination);
    internal abstract object? ReadContext(string context, string name);
    internal abstract object? ReadDeclare(string run, string? vKey);
    internal abstract int DeleteDerive(string id);
    internal abstract int InsertDerive(string context, string parent);
    internal abstract int InsertMergeContexts(string context, string name, long current);
    internal abstract int InsertWriteContext(string context, string name);
}
