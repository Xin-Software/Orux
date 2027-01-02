namespace Orux.Application.Exploration;

/// <summary>Identifies a half-open UTF-16 range within one memory revision.</summary>
public sealed record MemoryRange(string Id, long Revision, long Start, long End, long Length);

/// <summary>Describes a visible neighbour without loading its full memory.</summary>
public sealed record MemoryNeighbour(
    string Id,
    string Title,
    string Description,
    string Direction,
    string Kind,
    string Relationship)
{
    /// <summary>Allows SQLite to map a query with no rows and untyped JSON columns.</summary>
    public MemoryNeighbour()
        : this("", "", "", "", "", "")
    {
    }
}

/// <summary>Reads the local memory graph within an exchange boundary.</summary>
public interface IGraphReader
{
    /// <summary>Reads the latest visible rolling summary for one conversation.</summary>
    GraphMemory? LatestSummary(string thread);

    /// <summary>Reads a completed call from the active or a visible exchange.</summary>
    string? Call(string run, string id, int offset);

    /// <summary>Counts completed calls for the current run.</summary>
    int CallCount(string run);

    /// <summary>Resolves a stable address, including retired aliases.</summary>
    GraphMemory? Find(string id, long ceiling);

    /// <summary>Returns ranked memories visible at the supplied boundary.</summary>
    List<GraphMemory> Search(string terms, long ceiling, int limit, int offset = 0);

    /// <summary>Returns neighbours visible at this boundary.</summary>
    List<MemoryRelationship> Neighbours(string id, long ceiling);

    /// <summary>Streams summaries across all visible links in both directions.</summary>
    IEnumerable<MemoryNeighbour> NeighbourSummaries(string id, long ceiling);

    /// <summary>Checks whether this activation received the address.</summary>
    bool Known(string run, string id);

    /// <summary>Returns revisions delivered to this activation.</summary>
    Dictionary<string, long> Reads(string run);

    /// <summary>Checks active work and commitments before replacement.</summary>
    bool InUse(string id);

    /// <summary>Recovers an earlier successful write.</summary>
    string? Receipt(string run, string operation, string digest);
}

/// <summary>Writes one graph transition within the existing command transaction.</summary>
public interface IGraphStore : IGraphReader
{
    /// <summary>Gets the next free number inside the current write transaction.</summary>
    long NextMemoryNumber();

    /// <summary>Appends one revision and indexes its complete content.</summary>
    void Save(GraphMemory node, long[]? direct = null);

    /// <summary>Reserves the final exchange address before the first inference.</summary>
    string OpenExperience(string eventId);

    /// <summary>Registers a summary in conversation order.</summary>
    void AddSummary(string thread, string id);

    /// <summary>Indexes a validated association between active memories.</summary>
    void Connect(MemoryRelationship edge);

    /// <summary>Records a preview without granting a revision receipt.</summary>
    void Expose(string run, string id);

    /// <summary>Registers eligible addresses from immediate history or graph previews.</summary>
    void ExposeRecent(string run, string[] addresses);

    /// <summary>Tracks bodies by the digest of their tool result.</summary>
    void Track(string run, string operation, string digest, MemoryRange page);

    /// <summary>Reconciles tool results against the latest admitted prompt.</summary>
    void Present(string run, IReadOnlyDictionary<string, string> results);

    /// <summary>Checks for an unchanged body in the last admitted prompt.</summary>
    bool Present(string run, GraphMemory node);

    /// <summary>Returns distinct IDs supplied to the foreground model.</summary>
    List<string> Consulted(string run);

    /// <summary>Counts retrievals, including empty pages.</summary>
    void Access(string run, string operation, string method, int matches);

    /// <summary>Redirects incoming references and removes retired content from search.</summary>
    void Retire(string id, string destination, long now);

    /// <summary>Removes expired payloads while retaining retirement metadata.</summary>
    void Collect(long now);

    /// <summary>Persists an operation receipt in the same transaction.</summary>
    void Record(string run, string operation, string digest, string result);
}
