namespace Orux.Core.Storage;

internal abstract class LocalIntentsMap
{
    internal abstract object? ReadLocalUncertain(string run);
    internal abstract long? ReadOperationUncertain(string run);
}
