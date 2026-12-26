namespace Orux.Core.Storage;

internal abstract class BrainInstallMap
{
    internal abstract object? ReadReserveBrainSetup();
    internal abstract int DeleteConfigureBrain();
    internal abstract int InsertReserveBrainSetup();
}
