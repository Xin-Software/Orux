namespace Orux.Core.Storage;

internal abstract class PreferencesMap
{
    internal abstract object? GetWorkflowByOwner(string owner);
    internal abstract int InsertSetDefault(string owner, string? workflow);
}
