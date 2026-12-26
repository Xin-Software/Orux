namespace Orux.Core.Storage;

internal abstract class MemoryPresentationsMap
{
    internal sealed class DiscoveryViewRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
    }

    internal sealed class PresentRow
    {
        internal int Count { get; init; }
        internal int Bytes { get; init; }
    }

    internal sealed class ProcedureEffortRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Event { get; init; } = null!;
    }

    internal abstract List<DiscoveryViewRow> DiscoveryView(string run);
    internal abstract List<PresentRow> Present(string run);
    internal abstract List<ProcedureEffortRow> ProcedureEffort(
        string run,
        string procedureMemory,
        string profile);
    internal abstract int InsertPresent(string run, string matchId, long revision, int bytes);
}
