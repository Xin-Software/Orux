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
}
