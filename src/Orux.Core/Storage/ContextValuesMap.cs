namespace Orux.Core.Storage;

/// <summary>Defines storage operations for context values.</summary>
public abstract class ContextValuesMap
{
    /// <summary>Projects collect changes data from context values.</summary>
    public sealed class CollectChangesRow
    {
        /// <summary>Gets the new schema.</summary>
        public string? NewSchema { get; init; }
        /// <summary>Gets the name.</summary>
        public string Name { get; init; } = null!;
        /// <summary>Gets the current.</summary>
        public long Current { get; init; }
        /// <summary>Indicates whether matches applies.</summary>
        public bool Matches { get; init; }
    }

    /// <summary>Returns collect changes for context values.</summary>
    public abstract List<CollectChangesRow> CollectChanges(
        string source,
        string destination);
    /// <summary>Reads context values data for context.</summary>
    public abstract object? ReadContext(string context, string name);
    /// <summary>Reads context values data for declare.</summary>
    public abstract object? ReadDeclare(string run, string? vKey);
    /// <summary>Deletes context values data for derive.</summary>
    public abstract int DeleteDerive(string id);
    /// <summary>Inserts context values data for derive.</summary>
    public abstract int InsertDerive(string context, string parent);
    /// <summary>Inserts context values data for merge contexts.</summary>
    public abstract int InsertMergeContexts(string context, string name, long current);
    /// <summary>Inserts context values data for write context.</summary>
    public abstract int InsertWriteContext(string context, string name);
}
