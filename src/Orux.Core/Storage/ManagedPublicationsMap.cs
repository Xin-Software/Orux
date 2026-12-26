namespace Orux.Core.Storage;

internal abstract class ManagedPublicationsMap
{
    internal sealed class ComparePublicationRow
    {
        internal string Previous { get; init; } = null!;
        internal string Author { get; init; } = null!;
        internal string Rationale { get; init; } = null!;
        internal string Evidence { get; init; } = null!;
        internal string Created { get; init; } = null!;
    }

    internal abstract List<ComparePublicationRow> ComparePublication(
        string? id,
        string? version);
    internal abstract int InsertCompletePublication(string fileId);
}
