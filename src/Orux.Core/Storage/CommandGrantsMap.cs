namespace Orux.Core.Storage;

internal abstract class CommandGrantsMap
{
    internal abstract int InsertBindCommand(
        string grantId,
        string workflow,
        string environment,
        string revision);
}
