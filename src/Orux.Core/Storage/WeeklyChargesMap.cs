namespace Orux.Core.Storage;

internal abstract class WeeklyChargesMap
{
    internal sealed class BalanceRow
    {
        internal long Used { get; init; }
        internal long Held { get; init; }
        internal long Cost { get; init; }
        internal long Reserved { get; init; }
        internal long Unknown { get; init; }
        internal long UnknownTokens { get; init; }
        internal long UnknownCost { get; init; }
        internal long Unpriced { get; init; }
        internal long Breaches { get; init; }
        internal long Calls { get; init; }
    }

    internal abstract long? HasAttempt(string attempt);
    internal abstract long? ReadAuthorize(
        string? provider,
        string? model,
        string priceVersion,
        long ri,
        long ro);
    internal abstract List<BalanceRow> ReadBalance(long period);
    internal abstract object? ReadBudget(long period, string started);
    internal abstract object? ReadPeriod();
    internal abstract long? ReadSettleReported(string attempt, long? input, long? output);
    internal abstract int InsertReserveAttempt(
        string attempt,
        long period,
        string? price,
        long ri,
        long ro);
    internal abstract int UpdateVerifyUsage(string attempt, long input, long output);
}
