namespace Orux.Core.Storage;

/// <summary>Defines storage operations for reconciled.</summary>
public abstract class ReconciledMap
{
    /// <summary>Projects merge contexts data from reconciled.</summary>
    public sealed class MergeContextsRow
    {
        /// <summary>Gets the error.</summary>
        public string? Error { get; init; }
        /// <summary>Gets the destination.</summary>
        public string Destination { get; init; } = null!;
    }

    /// <summary>Returns merge contexts for reconciled.</summary>
    public abstract List<MergeContextsRow> MergeContexts(string source);
    /// <summary>Reads reconciled data for publish context.</summary>
    public abstract long? ReadPublishContext(string root);
    /// <summary>Inserts reconciled data for merge contexts.</summary>
    public abstract int InsertMergeContexts(string source, string? error);
}
