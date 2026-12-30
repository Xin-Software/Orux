namespace Orux.Application.Ports;

/// <summary>Stores the last durable continuation for each execution.</summary>
public interface ICheckpoints
{
    /// <summary>Records one completion per operation visit.</summary>
    void Complete(string run, string visit, string body);

    /// <summary>Reads a durable completion by operation visit.</summary>
    string? Receipt(string run, string visit);

    /// <summary>Reads a saved execution or returns null for a new run.</summary>
    string? Read(string run);

    /// <summary>Replaces a checkpoint only if its revision is current.</summary>
    void Save(string run, long expected, string body, bool observed = false);
}
