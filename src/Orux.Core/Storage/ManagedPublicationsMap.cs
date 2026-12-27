namespace Orux.Core.Storage;

/// <summary>Defines storage operations for managed publications.</summary>
public abstract class ManagedPublicationsMap
{
    /// <summary>Projects compare publication data from managed publications.</summary>
    public sealed class ComparePublicationRow
    {
        /// <summary>Gets the previous.</summary>
        public string Previous { get; init; } = null!;
        /// <summary>Gets the author.</summary>
        public string Author { get; init; } = null!;
        /// <summary>Gets the rationale.</summary>
        public string Rationale { get; init; } = null!;
        /// <summary>Gets the evidence.</summary>
        public string Evidence { get; init; } = null!;
        /// <summary>Gets the created.</summary>
        public string Created { get; init; } = null!;
    }

    /// <summary>Returns compare publication for managed publications.</summary>
    public abstract List<ComparePublicationRow> ComparePublication(
        string? id,
        string? version);
    /// <summary>Inserts managed publications data for complete publication.</summary>
    public abstract int InsertCompletePublication(string fileId);
}
