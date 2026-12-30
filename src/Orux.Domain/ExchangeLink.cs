namespace Orux.Domain;

/// <summary>Maintains the current relationship between two retained dialogue turns.</summary>
public sealed record ExchangeLink(long Newer, long Older, string Kind, long Revision)
{
    /// <summary>Checks the prior kind and optional assessment version before replacement.</summary>
    public bool Matches(string previous, long? expected) =>
        previous == Kind && (expected == null || expected == Revision);

    /// <summary>Rejects removal of a missing relationship.</summary>
    public bool CanChangeTo(string kind) =>
        kind == "none" ? Kind != "none" : ValidKind(kind);

    /// <summary>Lists the kinds that can connect two exchanges.</summary>
    public static bool ValidKind(string kind) =>
        kind is "supersedes" or "supports" or "contradicts" or "related";
}
