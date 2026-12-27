namespace Orux.Domain;

/// <summary>Reconciles a set of branch writes against their shared parent.</summary>
public sealed class ContextMerge(string destination)
{
    private readonly Dictionary<string, (string Source, long Revision)> changes = [];

    /// <summary>Gets the destination for all successful changes.</summary>
    public string Destination { get; } = destination;

    /// <summary>Gets the first error in deterministic branch order.</summary>
    public string? Error { get; private set; }

    /// <summary>Gets the selected revision of each variable.</summary>
    public IReadOnlyDictionary<string, (string Source, long Revision)> Changes => changes;

    /// <summary>Rejects a different parent and preserves failures from earlier attempts.</summary>
    public bool Include(string? parent, string? error, string? previous, string? failure)
    {
        if (parent != Destination)
            throw new InvalidDataException("context_parent_mismatch");
        if (previous != null && previous != Destination)
            throw new InvalidDataException("reconciliation_mismatch");
        Error ??= error ?? failure;
        return previous == null;
    }

    /// <summary>Rejects an incompatible schema or overlapping writes across branches.</summary>
    public void Apply(string source, string name, long revision, bool matches, bool compatible)
    {
        if (!compatible)
            Error ??= $"Incompatible session schema for {name} in {source} and {Destination}";
        if (!matches || !changes.TryAdd(name, (source, revision)))
        {
            string other = matches ? changes[name].Source : Destination;
            Error ??= $"Conflicting writes to {name} in {source} and {other}";
        }
    }
}
