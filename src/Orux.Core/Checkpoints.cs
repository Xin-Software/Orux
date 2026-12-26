namespace Orux.Core;

/// <summary>Stores the last durable continuation for each execution.</summary>
public interface ICheckpoints
{
    /// <summary>Reads a saved execution or returns null for a new run.</summary>
    string? Read(string run);

    /// <summary>Replaces a checkpoint only if its revision is current.</summary>
    void Save(string run, long expected, string body);
}
