namespace Orux.Persistence.Sqlite;

[LedgerTable("WeeklyCharges")]
internal sealed partial class SqliteUsageStore
{
    private long? HasAttempt(string attempt) =>
        db.Scalar<long?>("SELECT 1 FROM weekly_charges WHERE attempt=@attempt", new { attempt });

    public bool HasPriceConflict(
        string? provider,
        string? model,
        string priceVersion,
        long ri,
        long ro) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM weekly_charges w JOIN attempts a ON w.attempt=a.id
            WHERE a.provider=@provider AND a.model=@model AND price=@priceVersion AND (ri<>@ri
                OR ro<>@ro) LIMIT 1
            """,
            new { provider, model, priceVersion, ri, ro }) != null;

    public Balance ReadBalance(long period) =>
        db.Query<BalanceProjection>(
            """
            WITH entries AS (
                SELECT price,ri,ro,a.billing_state state,
                    coalesce(w.verified_input,CASE WHEN a.state='settled' THEN a.input END) i,
                    coalesce(w.verified_output,CASE WHEN a.state='settled' THEN a.output END) o,
                    a.input_cap ic,a.output_cap oc,
                    a.input>a.input_cap OR a.output>a.output_cap breach
            FROM weekly_charges w JOIN weekly_attempts a ON a.id=w.attempt WHERE period=@period
            )
            SELECT coalesce(sum(i+o),0) AS Used, coalesce(sum(ic+oc) FILTER(WHERE i IS NULL),
                0) AS Held, coalesce(sum(i*ri+o*ro),0) AS Cost, coalesce(sum(ic*ri+oc*ro)
                FILTER(WHERE i IS NULL),0) AS Reserved, count(*) FILTER(WHERE
                state='uncertain' AND i IS NULL) AS Unknown, coalesce(sum(ic+oc) FILTER(WHERE
                state='uncertain' AND i IS NULL),0) AS UnknownTokens,
                coalesce(sum(ic*ri+oc*ro) FILTER(WHERE state='uncertain' AND i IS NULL),0) AS
                UnknownCost , count(*) FILTER(WHERE price IS NULL) AS Unpriced, count(*)
                FILTER(WHERE breach) AS Breaches, count(*) AS Calls FROM entries
            """,
            new { period }).Select(r => new Balance(
            period,
            r.Used,
            r.Held,
            r.Cost,
            r.Reserved,
            r.Unknown,
            r.UnknownTokens,
            r.UnknownCost,
            r.Unpriced,
            r.Breaches,
            r.Calls)).Single();

    public long ReadBudget(long period, string started) =>
        db.Scalar<long>(
            """
            SELECT count(*) FROM weekly_charges w JOIN attempts a ON a.id=w.attempt
            WHERE period=@period AND a.started>=@started
            """,
            new { period, started });

    public long? LatestPeriod() =>
        db.Scalar<long?>("SELECT max(period) FROM weekly_charges");

    private long? HasReportedCharge(string attempt, long? input, long? output) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM weekly_charges WHERE attempt=@attempt AND verified_input IS NOT NULL
                AND (verified_input IS NOT @input OR verified_output IS NOT @output)
            """,
            new { attempt, input, output });

    public void ReserveWeeklyCharge(
        string attempt,
        long period,
        string? price,
        long ri,
        long ro) =>
        db.Execute(
            """
            INSERT INTO weekly_charges(attempt,period,price,ri,ro) VALUES(@attempt,@period,
                @price,@ri,@ro)
            """,
            new { attempt, period, price, ri, ro });

    public bool VerifyUsage(string attempt, long input, long output) =>
        db.Execute(
            """
            UPDATE weekly_charges SET verified_input=@input,verified_output=@output
            WHERE attempt=@attempt AND (verified_input IS NULL OR
                (verified_input=@input AND verified_output=@output))
            AND EXISTS(SELECT 1 FROM weekly_attempts
                WHERE id=@attempt AND billing_state='uncertain'
                AND @input BETWEEN 0 AND input_cap AND @output BETWEEN 0 AND output_cap)
            """,
            new { attempt, input, output }) == 1;

    /// <summary>Projects balance data from weekly charges.</summary>
    private sealed class BalanceProjection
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
}
