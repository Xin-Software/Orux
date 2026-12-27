namespace Orux.Core.Storage;

/// <summary>Defines storage operations for resolutions.</summary>
public abstract class ResolutionsMap
{
    /// <summary>Projects resolved data from resolutions.</summary>
    public sealed class ResolvedRow
    {
        /// <summary>Gets the type.</summary>
        public string Type { get; init; } = null!;
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public string Revision { get; init; } = null!;
    }

    /// <summary>Returns resolved for resolutions.</summary>
    public abstract List<ResolvedRow> Resolved(string run);
    /// <summary>Inserts resolutions data for write resolution.</summary>
    public abstract int InsertWriteResolution(
        string run,
        string type,
        string resourceId,
        string revision);
}
