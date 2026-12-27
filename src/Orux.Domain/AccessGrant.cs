namespace Orux.Domain;

/// <summary>Limits the authority that a parent can delegate to a child grant.</summary>
public sealed record AccessGrant(
    string Id,
    long Expires,
    bool CanIssue,
    int Depth,
    int Remaining,
    string? BrainVersion,
    IEnumerable<(string Operation, string Resource)> Scopes)
{
    /// <summary>Rejects any extension of the parent lifetime, scope or input allowance.</summary>
    public bool CanDelegate(AccessGrant child)
    {
        if (!CanIssue || Depth >= 8 || child.Expires > Expires || child.Remaining > Remaining)
            return false;
        return (child.BrainVersion == null || child.BrainVersion == BrainVersion)
            && !child.Scopes.Except(Scopes).Any();
    }

    /// <summary>Checks a scoped operation against this grant.</summary>
    public bool Allows(string operation, string resource) =>
        Scopes.Contains((operation, resource));

    /// <summary>Every ancestor must have one remaining input before admission.</summary>
    public bool CanCharge => Remaining > 0 && Depth > 0;

    /// <summary>A command credential cannot outlive its parent or exceed one minute.</summary>
    public long CredentialExpiry(long now) => Math.Min(Expires, now + 60);
}
