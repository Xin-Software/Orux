namespace Orux.Core.Storage;

/// <summary>Defines storage operations for weekly charges.</summary>
public abstract class WeeklyChargesMap
{
    /// <summary>Projects balance data from weekly charges.</summary>
    public sealed class BalanceRow
    {
        /// <summary>Gets the used.</summary>
        public long Used { get; init; }
        /// <summary>Gets the held.</summary>
        public long Held { get; init; }
        /// <summary>Gets the cost.</summary>
        public long Cost { get; init; }
        /// <summary>Gets the reserved.</summary>
        public long Reserved { get; init; }
        /// <summary>Gets the unknown.</summary>
        public long Unknown { get; init; }
        /// <summary>Gets the unknown tokens.</summary>
        public long UnknownTokens { get; init; }
        /// <summary>Gets the unknown cost.</summary>
        public long UnknownCost { get; init; }
        /// <summary>Gets the unpriced.</summary>
        public long Unpriced { get; init; }
        /// <summary>Gets the breaches.</summary>
        public long Breaches { get; init; }
        /// <summary>Gets the calls.</summary>
        public long Calls { get; init; }
    }

    /// <summary>Checks for matching attempt records in weekly charges.</summary>
    public abstract long? HasAttempt(string attempt);
    /// <summary>Reads weekly charges data for authorize.</summary>
    public abstract long? ReadAuthorize(
        string? provider,
        string? model,
        string priceVersion,
        long ri,
        long ro);
    /// <summary>Reads weekly charges data for balance.</summary>
    public abstract List<BalanceRow> ReadBalance(long period);
    /// <summary>Reads weekly charges data for budget.</summary>
    public abstract object? ReadBudget(long period, string started);
    /// <summary>Reads weekly charges data for period.</summary>
    public abstract object? ReadPeriod();
    /// <summary>Reads weekly charges data for settle reported.</summary>
    public abstract long? ReadSettleReported(string attempt, long? input, long? output);
    /// <summary>Inserts weekly charges data for reserve attempt.</summary>
    public abstract int InsertReserveAttempt(
        string attempt,
        long period,
        string? price,
        long ri,
        long ro);
    /// <summary>Updates weekly charges data for verify usage.</summary>
    public abstract int UpdateVerifyUsage(string attempt, long input, long output);
}
