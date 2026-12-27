namespace Orux.Core.Storage;

/// <summary>Defines storage operations for brain config.</summary>
public abstract class BrainConfigMap
{
    /// <summary>Reads brain config data for config.</summary>
    public abstract object? ReadConfig();
    /// <summary>Inserts brain config data for store brain.</summary>
    public abstract int InsertStoreBrain(string document);
}
