namespace Orux.Core.Storage;

/// <summary>Defines storage operations for tool artifacts.</summary>
public abstract class ToolArtifactsMap
{
    /// <summary>Projects artifact page data from tool artifacts.</summary>
    public sealed class ArtifactPageRow
    {
        /// <summary>Gets the content.</summary>
        public string Content { get; init; } = null!;
        /// <summary>Gets the length.</summary>
        public int Length { get; init; }
    }

    /// <summary>Projects tool artifacts data from tool artifacts.</summary>
    public sealed class ToolArtifactsRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the size.</summary>
        public int Size { get; init; }
        /// <summary>Gets the expires.</summary>
        public long Expires { get; init; }
    }

    /// <summary>Returns artifact page for tool artifacts.</summary>
    public abstract List<ArtifactPageRow> ArtifactPage(
        string run,
        string id,
        long expires,
        long offset,
        int limit);
    /// <summary>Returns artifact text for tool artifacts.</summary>
    public abstract List<string> ArtifactText(string run, string call, long expires);
    /// <summary>Reads tool artifacts data for store tool artifact.</summary>
    public abstract object? ReadStoreToolArtifact();
    /// <summary>Reads tool artifacts data for store tool artifact coalesce.</summary>
    public abstract object? ReadStoreToolArtifactCoalesce(string root);
    /// <summary>Returns tool artifacts for tool artifacts.</summary>
    public abstract List<ToolArtifactsRow> ToolArtifacts(string run, long expires);
    /// <summary>Deletes tool artifacts data for store tool artifact.</summary>
    public abstract int DeleteStoreToolArtifact(long now);
    /// <summary>Inserts tool artifacts data for store tool artifact.</summary>
    public abstract int InsertStoreToolArtifact(
        string call,
        string run,
        string root,
        long expires,
        string body,
        int size);
}
