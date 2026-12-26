namespace Orux.Core.Storage;

internal abstract class ResolutionsMap
{
    internal sealed class ResolvedRow
    {
        internal string Type { get; init; } = null!;
        internal string Id { get; init; } = null!;
        internal string Revision { get; init; } = null!;
    }

    internal abstract List<ResolvedRow> Resolved(string run);
    internal abstract int InsertWriteResolution(
        string run,
        string type,
        string resourceId,
        string revision);
}
