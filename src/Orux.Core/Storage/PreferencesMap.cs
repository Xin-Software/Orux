namespace Orux.Core.Storage;

/// <summary>Defines storage operations for preferences.</summary>
public abstract class PreferencesMap
{
    /// <summary>Gets workflow by owner.</summary>
    public abstract object? GetWorkflowByOwner(string owner);
    /// <summary>Inserts preferences data for set default.</summary>
    public abstract int InsertSetDefault(string owner, string? workflow);
}
