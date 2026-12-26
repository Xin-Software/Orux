namespace Orux.Core.Storage;

internal abstract class BrainConfigMap
{
    internal abstract object? ReadConfig();
    internal abstract int InsertStoreBrain(string document);
}
