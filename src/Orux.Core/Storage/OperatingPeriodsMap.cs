namespace Orux.Core.Storage;

internal abstract class OperatingPeriodsMap
{
    internal abstract int InsertReserveAttempt(long period, long? tokens, long? gbpNano);
}
