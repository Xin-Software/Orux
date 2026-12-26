namespace Orux.Core.Storage;

internal abstract class ToolArtifactsMap
{
    internal sealed class ArtifactPageRow
    {
        internal string Content { get; init; } = null!;
        internal int Length { get; init; }
    }

    internal sealed class ToolArtifactsRow
    {
        internal string Id { get; init; } = null!;
        internal int Size { get; init; }
        internal long Expires { get; init; }
    }

    internal abstract List<ArtifactPageRow> ArtifactPage(
        string run,
        string id,
        long expires,
        long offset,
        int limit);
    internal abstract List<string> ArtifactText(string run, string call, long expires);
    internal abstract object? ReadStoreToolArtifact();
    internal abstract object? ReadStoreToolArtifactCoalesce(string root);
    internal abstract List<ToolArtifactsRow> ToolArtifacts(string run, long expires);
    internal abstract int DeleteStoreToolArtifact(long now);
    internal abstract int InsertStoreToolArtifact(
        string call,
        string run,
        string root,
        long expires,
        string body,
        int size);
}
