namespace Orux.Domain;

/// <summary>Protects the original source, type, visibility and version history.</summary>
public sealed record Document(
    string Id,
    string Run,
    string Name,
    bool Personal,
    int Version,
    long Revision)
{
    /// <summary>Creates the first revision only for a new document.</summary>
    public static Document? Create(
        string id,
        string run,
        string name,
        bool personal,
        int version,
        long expected,
        bool changeType) =>
        !changeType && expected == 0 ? new(id, run, name, personal, version, 1) : null;

    /// <summary>Updates the document or advances it to a newer schema.</summary>
    public Document? Revise(
        string run,
        string name,
        bool personal,
        int version,
        long expected,
        bool changeType)
    {
        if (Revision != expected || Run != run || Name != name || Personal != personal)
            return null;
        if (changeType ? Version >= version : Version != version)
            return null;
        return this with { Revision = Revision + 1, Version = version };
    }

    /// <summary>Checks the number, identity and kind of outgoing links.</summary>
    public static bool ValidLinks(string id, IEnumerable<(string? Kind, string? Id)> links)
    {
        var seen = new HashSet<(string?, string?)>();
        foreach ((string? Kind, string? Id) link in links)
        {
            if (link.Kind is not ("supports" or "contradicts" or "supersedes")
                || link.Id == id || !seen.Add(link) || seen.Count > 8)
                return false;
        }
        return true;
    }
}
