namespace Orux.Domain;

/// <summary>Restricts retries to the original checkpoint and input.</summary>
public sealed record ExternalDecision(string Checkpoint, string Digest, string Outcome)
{
    /// <summary>Checks the idempotency key binding.</summary>
    public bool Matches(string checkpoint, string digest) =>
        Checkpoint == checkpoint && Digest == digest;

    /// <summary>Limits decisions per execution.</summary>
    public static bool HasCapacity(long count) => count < 16;
}
