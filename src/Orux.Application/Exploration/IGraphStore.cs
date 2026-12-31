namespace Orux.Application.Exploration;

/// <summary>Reads the local experimental graph within an exchange boundary.</summary>
public interface IGraphReader
{
    /// <summary>Resolves a stable address, including retired aliases.</summary>
    GraphMemory? Find(string id, long ceiling);

    /// <summary>Returns ranked memories visible at the supplied boundary.</summary>
    List<GraphMemory> Search(string terms, long ceiling, int limit);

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
    /// <summary>Appends one revision and indexes its current text.</summary>
    void Save(GraphMemory node);

    /// <summary>Records a full read for conflict detection.</summary>
    void Read(string run, GraphMemory node);

    /// <summary>Redirects incoming references and removes retired content from search.</summary>
    void Retire(string id, string destination, long now);

    /// <summary>Removes expired payloads while retaining retirement metadata.</summary>
    void Collect(long now);

    /// <summary>Persists an operation receipt in the same transaction.</summary>
    void Record(string run, string operation, string digest, string result);
}
