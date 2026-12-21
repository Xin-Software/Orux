using Orux.Core;

namespace Orux.Persistence.Sqlite;

// One installation owns every admission. Never sum lineage projections for billing.
internal sealed partial class SqliteAccounting
{
    private const long Scale = 1000000000;
    private const int Week = 604800;

    internal long Period()
    {
        DateTime today = clock.GetUtcNow().UtcDateTime.Date;
        int days = ((int)today.DayOfWeek + 6) % 7;
        long monday = new DateTimeOffset(today.AddDays(-days)).ToUnixTimeSeconds();
        long? latest = writer.Scalar("SELECT max(period) FROM weekly_charges") as long?;
        return Math.Max(monday, latest ?? monday);
    }

    private sealed record Balance(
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
        long Calls
    )
    {
        internal long? Tokens(WeeklyBudget policy) => policy.Tokens - Used - Held;
        internal long? Money(WeeklyBudget policy) =>
            (long?)(policy.Gbp * Scale) - Cost - Reserved;

        internal string? Restriction(WeeklyBudget policy) =>
            Ceiling(policy) ?? (AllowsNewWork(policy) ? null : RunStore.HeldReason);

        internal bool AllowsNewWork(WeeklyBudget policy) =>
            !(policy.OperatingTokens - Used - Held <= 0
                || policy.OperatingGbp * Scale - Cost - Reserved <= 0);

        internal string? Ceiling(WeeklyBudget policy)
        {
            if (Breaches > 0)
                return "weekly_bound_violation";
            if ((policy.Gbp != null || policy.OperatingGbp != null) && Unpriced > 0)
                return "weekly_unpriced_history";
            return policy.Models!.Any(m => Available(m, policy) > 0)
                ? null : "weekly_budget_exhausted";
        }

        internal bool FullRequestFits(BudgetModel model, WeeklyBudget policy)
        {
            if (Available(model, policy) < model.OutputBound)
                return false;
            long cost = Rate(model.InputPerMillion) * model.InputBound
                + Rate(model.OutputPerMillion) * model.OutputBound;
            return !(policy.OperatingTokens - Used - Held < model.InputBound + model.OutputBound
                || policy.OperatingGbp * Scale - Cost - Reserved < cost);
        }

        internal int Available(BudgetModel model, WeeklyBudget policy)
        {
            long count = model.OutputBound;
            if (Tokens(policy) is long tokens)
                count = Math.Min(count, tokens - model.InputBound);
            if (Money(policy) is long money)
            {
                money -= Rate(model.InputPerMillion) * model.InputBound;
                long price = Rate(model.OutputPerMillion);
                if (money < 0)
                    return 0;
                if (price > 0)
                    count = Math.Min(count, money / price);
            }
            return (int)Math.Max(0, count);
        }
    }

    private static long Rate(decimal? value) => (long)(1000 * (value ?? 0));

    private Balance ReadBalance(long period) => writer.Rows(
        """
        WITH entries AS (
            SELECT price,ri,ro,a.billing_state state,
                coalesce(w.verified_input,CASE WHEN a.state='settled' THEN a.input END) i,
                coalesce(w.verified_output,CASE WHEN a.state='settled' THEN a.output END) o,
                a.input_cap ic,a.output_cap oc,
                a.input>a.input_cap OR a.output>a.output_cap breach
            FROM weekly_charges w JOIN weekly_attempts a ON a.id=w.attempt WHERE period=$0
        )
        SELECT coalesce(sum(i+o),0),coalesce(sum(ic+oc) FILTER(WHERE i IS NULL),0),
            coalesce(sum(i*ri+o*ro),0),coalesce(sum(ic*ri+oc*ro) FILTER(WHERE i IS NULL),0),
            count(*) FILTER(WHERE state='uncertain' AND i IS NULL),
            coalesce(sum(ic+oc) FILTER(WHERE state='uncertain' AND i IS NULL),0),
            coalesce(sum(ic*ri+oc*ro) FILTER(WHERE state='uncertain' AND i IS NULL),0),
            count(*) FILTER(WHERE price IS NULL),count(*) FILTER(WHERE breach),count(*)
        FROM entries
        """,
        r => new Balance(
            period,
            r.GetInt64(0),
            r.GetInt64(1),
            r.GetInt64(2),
            r.GetInt64(3),
            r.GetInt64(4),
            r.GetInt64(5),
            r.GetInt64(6),
            r.GetInt64(7),
            r.GetInt64(8),
            r.GetInt64(9)
        ),
        period
    ).Single();

    internal string? BudgetCue()
    {
        lock (writer.Sync)
        {
            if (Limits.Weekly is not { } policy)
                return null;
            Balance b = ReadBalance(Period());
            if (b.Unknown == 0 && b.Restriction(policy) == null && policy.Models!.All(
                m => b.FullRequestFits(m, policy)
            ))
                return null;
            return "Shared allowance constrained or unsettled. Check budget before costly work.";
        }
    }

    internal object Budget()
    {
        lock (writer.Sync)
        {
            if (Limits.Weekly is not { } policy)
                return new { enabled = false };
            Balance b = ReadBalance(Period());
            return new
            {
                enabled = true,
                scope = "installation",
                resetAt = DateTimeOffset.FromUnixTimeSeconds(b.Period + Week),
                requests = b.Calls,
                recentRequests = writer.Scalar(
                    """
                    SELECT count(*) FROM weekly_charges w JOIN attempts a ON a.id=w.attempt
                    WHERE period=$0 AND a.started>=$1
                    """,
                    b.Period,
                    clock.GetUtcNow().AddHours(-1).ToString("O")
                ),
                policy = policy.Operating ? "operating" : "strict",
                operatingTokens = policy.OperatingTokens,
                operatingGbp = policy.OperatingGbp,
                operatingRemainingTokens = policy.OperatingTokens - b.Used - b.Held,
                operatingRemainingGbp = b.Unpriced == 0
                    ? policy.OperatingGbp - (b.Cost + b.Reserved) / (decimal)Scale : null,
                overdrawnTokens = Math.Max(0, b.Used - (policy.OperatingTokens ?? b.Used)),
                overdrawnGbp = Math.Max(
                    0,
                    (b.Cost / (decimal)Scale - policy.OperatingGbp) ?? 0
                ),
                held = HeldWork(),
                tokens = policy.Tokens,
                usedTokens = b.Used,
                reservedTokens = b.Held,
                remainingTokens = b.Tokens(policy),
                gbp = policy.Gbp,
                calculatedGbp = b.Unpriced == 0 ? b.Cost / (decimal?)Scale : null,
                reservedGbp = b.Unpriced == 0 ? b.Reserved / (decimal?)Scale : null,
                remainingGbp = b.Unpriced == 0 ? b.Money(policy) / (decimal)Scale : null,
                uncertain = b.Unknown,
                uncertainTokensHeld = b.UnknownTokens,
                uncertainGbpHeld = b.Unpriced == 0 ? b.UnknownCost / (decimal?)Scale : null,
                estimatedTokens = (long?)null,
                restriction = b.Restriction(policy),
                limits = new { Limits.Tools, Limits.Calls, Limits.Activities },
            };
        }
    }

    internal bool WeeklyAvailable()
    {
        lock (writer.Sync)
            return Limits.Weekly is not { } policy
                || ReadBalance(Period()).Restriction(policy) == null;
    }

    private (long Period, BudgetModel Model, OutputLimit Limit) Authorize(
        WeeklyBudget policy,
        string? provider,
        string? model,
        OutputLimit output
    )
    {
        BudgetModel binding = policy.Models!.SingleOrDefault(
            m => m.Provider == provider && m.Model == model
        ) ?? throw new InvalidOperationException("weekly_unsupported_model");
        if (binding.PriceVersion != null && writer.Scalar(
            """
            SELECT 1 FROM weekly_charges w JOIN attempts a ON w.attempt=a.id
            WHERE a.provider=$0 AND a.model=$1 AND price=$2 AND (ri<>$3 OR ro<>$4) LIMIT 1
            """,
            provider,
            model,
            binding.PriceVersion,
            Rate(binding.InputPerMillion),
            Rate(binding.OutputPerMillion)
        ) != null)
            throw new InvalidOperationException("weekly_price_version_conflict");
        Balance b = ReadBalance(Period());
        if (b.Ceiling(policy) is string reason)
            throw new InvalidOperationException(reason);
        int available = b.Available(binding, policy);
        if (available < 1)
            throw new InvalidOperationException("weekly_budget_exhausted");
        return (b.Period, binding, output.Narrow(available, "weekly"));
    }

    internal object VerifyUsage(string attempt, long input, long output) => writer.Write(
        () =>
        {
            if (writer.Exec(
                """
                UPDATE weekly_charges SET verified_input=$1,verified_output=$2
                WHERE attempt=$0 AND (verified_input IS NULL OR
                    (verified_input=$1 AND verified_output=$2))
                AND EXISTS(SELECT 1 FROM weekly_attempts
                    WHERE id=$0 AND billing_state='uncertain'
                    AND $1 BETWEEN 0 AND input_cap AND $2 BETWEEN 0 AND output_cap)
                """,
                attempt,
                input,
                output
            ) != 1)
                throw new ApiError(409, "weekly_verification_conflict");
            return new { attempt, input, output };
        }
    );
}

public sealed partial class RunStore
{
    internal long WeeklyReset() => accounting.Period() + 604800;
    internal bool WeeklyAvailable() => accounting.WeeklyAvailable();
    internal string? BudgetCue() => accounting.BudgetCue();
    internal object WeeklyUsage() => accounting.Budget();

    internal object VerifyUsage(string attempt, long input, long output) =>
        accounting.VerifyUsage(attempt, input, output);
}
