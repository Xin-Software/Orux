namespace Orux.Domain;

/// <summary>Names a stable destination and explains its relevance.</summary>
public sealed record MemoryArc(string Id, string Description);

/// <summary>Describes a directed association independently of either memory body.</summary>
public sealed record MemoryRelationship(string Source, string Target, string Kind, string Label)
{
    /// <summary>Checks endpoints and separates evidence lineage from model associations.</summary>
    public bool Valid()
    {
        if (string.IsNullOrWhiteSpace(Source) || string.IsNullOrWhiteSpace(Target)
            || Source == Target)
            return false;
        if (Kind is not ("semantic" or "consultation" or "provenance"))
            return false;
        return !string.IsNullOrWhiteSpace(Label) && Label.Length <= 240 && !Label.Contains('\0');
    }
}

/// <summary>Contains the model-authored part of a memory.</summary>
public sealed record MemoryBody(
    string Title,
    string Description,
    string Content,
    MemoryArc[]? Links = null)
{
    /// <summary>Validates a bounded set of distinct described links.</summary>
    public bool Valid(string id)
    {
        if (!Fits(Title, 160) || !Fits(Description, 512) || !Fits(Content, 8192))
            return false;
        HashSet<string> seen = [id];
        return Links == null || (Links.Length <= 16 && Links.All(
            link => link != null && Fits(link.Id, 80) && Fits(link.Description, 240)
                && seen.Add(link.Id)));
    }

    private static bool Fits(string? text, int limit) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= limit && !text.Contains('\0');
}

/// <summary>Tracks immutable revisions and their visibility dependencies.</summary>
public sealed record GraphMemory(
    string Id,
    long Revision,
    long Created,
    long Updated,
    bool Protected,
    long[] Sources,
    MemoryBody Body)
{
    /// <summary>Identifies the original exchange for a source sequence.</summary>
    public bool IsOriginal() => Sources is [long sequence] && Id == $"m{sequence}";

    /// <summary>Requires a current read before an update.</summary>
    public bool Editable(long expected) => !Protected && !IsOriginal() && expected == Revision;

    /// <summary>Only mature, unprotected summaries may be replaced by a different node.</summary>
    public bool Replaceable(string destination, long read, long now) =>
        Id != destination && Editable(read) && Updated <= now - 7 * 86400;

    /// <summary>Preserves prior versions for a recovery period after replacement.</summary>
    public static bool Expired(long created, long retired, long now) =>
        created <= now - 30 * 86400 && retired <= now - 23 * 86400;
}
