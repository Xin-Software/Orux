namespace Orux.Domain;

/// <summary>Protects an editable design from writes based on stale revisions.</summary>
public sealed record WorkflowRevision(string Id, long Revision)
{
    /// <summary>Checks the editor's revision before allocating a new ledger sequence.</summary>
    public bool Matches(long expected) => Revision == expected;
}
