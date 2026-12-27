namespace Orux.Core.Storage;

/// <summary>Defines storage operations for command grants.</summary>
public abstract class CommandGrantsMap
{
    /// <summary>Requests the insert bind operation.</summary>
    public abstract int InsertBindCommand(
        string grantId,
        string workflow,
        string environment,
        string revision);
}
