using Orux.Core;

namespace Orux.Application.Ledger;

// One installation owns every admission. Never sum lineage projections for billing.
internal sealed partial class LedgerAccounting
{
    internal const long Scale = 1000000000;
    internal const int Week = 604800;

    internal long Period()
    {
        DateTime today = clock.GetUtcNow().UtcDateTime.Date;
        int days = ((int)today.DayOfWeek + 6) % 7;
        long monday = new DateTimeOffset(today.AddDays(-days)).ToUnixTimeSeconds();
        long? latest = writer.Usage.WeeklyCharges.ReadPeriod() as long?;
        return Math.Max(monday, latest ?? monday);
    }

    internal sealed record Balance(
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
        internal long? Tokens(WeeklyBudget policy) => policy.Tokens - Used - Held;
        internal long? Money(WeeklyBudget policy) =>
            (long?)(policy.Gbp * Scale) - Cost - Reserved;

        internal string? Restriction(WeeklyBudget policy) =>
            Ceiling(policy) ?? (AllowsNewWork(policy) ? null : BudgetPolicy.HeldReason);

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

    internal static long Rate(decimal? value) => (long)(1000 * (value ?? 0));

    internal Balance ReadBalance(long period) =>
        writer.Usage.WeeklyCharges.ReadBalance(period).Select(r => new Balance(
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

    internal (long Period, BudgetModel Model, OutputLimit Limit) Authorize(
        WeeklyBudget policy,
        string? provider,
        string? model,
        OutputLimit output)
    {
        BudgetModel binding = policy.Models!.SingleOrDefault(
            m => m.Provider == provider
                && m.Model == model)
                    ?? throw new InvalidOperationException("weekly_unsupported_model");
        if (binding.PriceVersion != null && writer.Usage.WeeklyCharges.ReadAuthorize(
                                provider,
                                model,
                                binding.PriceVersion,
                                Rate(binding.InputPerMillion),
                                Rate(binding.OutputPerMillion)) != null)
            throw new InvalidOperationException("weekly_price_version_conflict");
        Balance b = ReadBalance(Period());
        if (b.Ceiling(policy) is string reason)
            throw new InvalidOperationException(reason);
        int available = b.Available(binding, policy);
        if (available < 1)
            throw new InvalidOperationException("weekly_budget_exhausted");
        return (b.Period, binding, output.Narrow(available, "weekly"));
    }
}

public sealed partial class BudgetPolicy
{
    internal long WeeklyReset() => accounting.Period() + 604800;
    internal bool WeeklyAvailable() => writer.Queries.Get<WeeklyAvailableQuery, bool>(
        new WeeklyAvailableQuery()).Value;
    /// <summary>Returns usage for the week.</summary>
    public object WeeklyUsage() => writer.Queries.Get<BudgetQuery, object>(
        new BudgetQuery()).Value;

    /// <summary>Checks the recorded usage.</summary>
    public object VerifyUsage(string attempt, long input, long output) =>
        writer.Commands.Send<VerifyUsageCommand, object>(
            new VerifyUsageCommand(attempt, input, output)).Value;
}
