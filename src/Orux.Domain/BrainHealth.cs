namespace Orux.Domain;

/// <summary>Determines whether the coordinator can accept another operator event.</summary>
public readonly record struct BrainHealth(bool Enabled, int Failures)
{
    /// <summary>Stops immediately on uncertainty or after three consecutive failures.</summary>
    public BrainHealth Reject(bool uncertain) =>
        new(Enabled && !uncertain && Failures < 2, Failures + 1);

    /// <summary>Resets the failure count when the operator activates a revision.</summary>
    public static BrainHealth Activated => new(true, 0);
}
