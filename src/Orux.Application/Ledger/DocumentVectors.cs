namespace Orux.Application.Ledger;

/// <summary>Carries embedding job data.</summary>
public sealed record EmbeddingJob(
    string Id,
    long Revision,
    string Hash,
    string Model,
    string Input);
