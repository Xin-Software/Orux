namespace Orux.Core.Storage;

/// <summary>Defines storage operations for recall ambiguities.</summary>
public abstract class RecallAmbiguitiesMap
{
    /// <summary>Inserts recall ambiguities data for trace recall.</summary>
    public abstract int InsertTraceRecall(string attempt, string root, string digest);
}
