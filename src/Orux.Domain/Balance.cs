namespace Orux.Domain;

/// <summary>Tracks weekly consumption including reservations and uncertain work.</summary>
public sealed record Balance(
    long Period,
    long Used,
    long Held,
    long Cost,
    long Reserved,
    long Unknown,
    long UnknownTokens,
    long UnknownCost,
    long Unpriced,
    long Breaches,
    long Calls)
{
    /// <summary>Gets the monetary scale used in ledger entries.</summary>
    public const long Scale = 1000000000;

    /// <summary>Calculates tokens left after reservations.</summary>
    public long? Tokens(long? limit) => limit - Used - Held;

    /// <summary>Calculates money left after reservations.</summary>
    public long? Money(decimal? limit) => (long?)(limit * Scale) - Cost - Reserved;

    /// <summary>Checks the operating thresholds before admitting new work.</summary>
    public bool AllowsNewWork(long? tokens, decimal? gbp) =>
        !(Tokens(tokens) <= 0 || Money(gbp) <= 0);

    /// <summary>Computes the output ceiling after reserving the maximum input cost.</summary>
    public int Available(
        long? limit,
        decimal? gbp,
        long input,
        long output,
        long inputRate,
        long outputRate)
    {
        if (Tokens(limit) is long tokens)
            output = Math.Min(output, tokens - input);
        if (Money(gbp) is long money)
        {
            money -= inputRate * input;
            if (money < 0)
                return 0;
            if (outputRate > 0)
                output = Math.Min(output, money / outputRate);
        }
        return (int)Math.Max(0, output);
    }
}
