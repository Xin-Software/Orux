namespace Orux.Contracts;

/// <summary>Identifies a saved or forgotten memory by source execution and revision.</summary>
public sealed record MemoryRevision(string RunId, long Revision);

/// <summary>Describes an operator note and its provenance.</summary>
public sealed record OperatorMemory(
    string RunId,
    string? SessionId,
    long Revision,
    string Text,
    string Created);

/// <summary>Returns a bounded set of visible memories and the next available offset.</summary>
public sealed record MemoryPage(IReadOnlyList<OperatorMemory> Items, long? NextOffset);
