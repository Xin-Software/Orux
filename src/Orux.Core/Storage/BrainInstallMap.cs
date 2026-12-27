namespace Orux.Core.Storage;

/// <summary>Defines storage operations for brain install.</summary>
public abstract class BrainInstallMap
{
    /// <summary>Reads brain install data for reserve brain setup.</summary>
    public abstract object? ReadReserveBrainSetup();
    /// <summary>Deletes brain install data for configure brain.</summary>
    public abstract int DeleteConfigureBrain();
    /// <summary>Inserts brain install data for reserve brain setup.</summary>
    public abstract int InsertReserveBrainSetup();
}
