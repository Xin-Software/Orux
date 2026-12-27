namespace Orux.Domain;

/// <summary>Binds an idempotency key to a promise and the stimulus that created it.</summary>
public sealed record Commitment(string Id, string Event, string Proposal)
{
    /// <summary>Accepts only an exact replay of an existing promise.</summary>
    public bool Matches(Commitment other) =>
        Id == other.Id && Event == other.Event && Proposal == other.Proposal;
}
