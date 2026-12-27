namespace Orux.Core.Storage;

/// <summary>Defines storage operations for memory presentations.</summary>
public abstract class MemoryPresentationsMap
{
    /// <summary>Projects discovery view data from memory presentations.</summary>
    public sealed class DiscoveryViewRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
    }

    /// <summary>Projects present data from memory presentations.</summary>
    public sealed class PresentRow
    {
        /// <summary>Gets the count.</summary>
        public int Count { get; init; }
        /// <summary>Gets the bytes.</summary>
        public int Bytes { get; init; }
    }

    /// <summary>Projects procedure effort data from memory presentations.</summary>
    public sealed class ProcedureEffortRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
    }

    /// <summary>Returns discovery view for memory presentations.</summary>
    public abstract List<DiscoveryViewRow> DiscoveryView(string run);
    /// <summary>Returns present for memory presentations.</summary>
    public abstract List<PresentRow> Present(string run);
    /// <summary>Returns procedure effort for memory presentations.</summary>
    public abstract List<ProcedureEffortRow> ProcedureEffort(
        string run,
        string procedureMemory,
        string profile);
    /// <summary>Inserts memory presentations data for present.</summary>
    public abstract int InsertPresent(string run, string matchId, long revision, int bytes);
}
