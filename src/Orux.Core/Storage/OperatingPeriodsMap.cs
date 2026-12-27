namespace Orux.Core.Storage;

/// <summary>Defines storage operations for operating periods.</summary>
public abstract class OperatingPeriodsMap
{
    /// <summary>Inserts operating periods data for reserve attempt.</summary>
    public abstract int InsertReserveAttempt(long period, long? tokens, long? gbpNano);
}
