namespace Orux.Domain;

/// <summary>Carries new session data.</summary>
public sealed record NewSession(
    string Id,
    string Owner,
    string Workflow,
    string? DraftVersion,
    string? Workspace,
    string? WorkspaceRevision,
    string? Environment,
    string? EnvironmentRevision);

/// <summary>Owns session labels independently of the workflow and environment pins.</summary>
public sealed record Session(string Owner, string Id, string? Title, bool Archived)
{
    /// <summary>Checks the installation limit before creating a session.</summary>
    public static bool HasCapacity(long count) => count < 10000;

    /// <summary>Preserves omitted fields and rejects control characters before trimming.</summary>
    public Session? Relabel(string? title, bool? archived)
    {
        if (title != null && (title.Length > 96 || title.Any(char.IsControl)))
            return null;
        return this with { Title = title?.Trim() ?? Title, Archived = archived ?? Archived };
    }
}
