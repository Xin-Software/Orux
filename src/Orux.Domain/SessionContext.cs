namespace Orux.Domain;

/// <summary>Protects the ownership of session snapshots.</summary>
public sealed record SessionContext(string Id, string? Parent, string? Error)
{
    /// <summary>Checks ownership before reusing an existing branch snapshot.</summary>
    public bool NeedsSnapshot(string parent, bool refresh)
    {
        if (Parent != parent)
            throw new InvalidDataException("context_parent_mismatch");
        return refresh;
    }
}
