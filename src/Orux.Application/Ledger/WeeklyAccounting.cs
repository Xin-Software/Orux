using Orux.Core;

namespace Orux.Application.Ledger;

// One installation owns every admission. Never sum lineage projections for billing.
internal sealed partial class LedgerAccounting
{
    internal const long Scale = Balance.Scale;
    internal const int Week = 604800;

    internal long Period()
    {
        DateTime today = clock.GetUtcNow().UtcDateTime.Date;
        int days = ((int)today.DayOfWeek + 6) % 7;
        long monday = new DateTimeOffset(today.AddDays(-days)).ToUnixTimeSeconds();
        long? latest = writer.Usage.ReadPeriod() as long?;
        return Math.Max(monday, latest ?? monday);
    }

    internal static long Rate(decimal? value) => (long)(1000 * (value ?? 0));

    internal Balance ReadBalance(long period) =>
        writer.Usage.ReadBalance(period);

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
        if (binding.PriceVersion != null && writer.Usage.ReadAuthorize(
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

internal static class Allowance
{
    internal static long? Tokens(this Balance b, WeeklyBudget p) => b.Tokens(p.Tokens);

    internal static long? Money(this Balance b, WeeklyBudget p) => b.Money(p.Gbp);

    internal static string? Restriction(this Balance b, WeeklyBudget p) =>
        b.Ceiling(p) ?? (b.AllowsNewWork(p) ? null : BudgetPolicy.HeldReason);

    internal static bool AllowsNewWork(this Balance b, WeeklyBudget p) =>
        b.AllowsNewWork(p.OperatingTokens, p.OperatingGbp);

    internal static string? Ceiling(this Balance b, WeeklyBudget p)
    {
        if (b.Breaches > 0)
            return "weekly_bound_violation";
        if ((p.Gbp != null || p.OperatingGbp != null) && b.Unpriced > 0)
            return "weekly_unpriced_history";
        return p.Models!.Any(m => b.Available(m, p) > 0) ? null : "weekly_budget_exhausted";
    }

    internal static int Available(this Balance b, BudgetModel model, WeeklyBudget p) =>
        b.Available(
            p.Tokens,
            p.Gbp,
            model.InputBound,
            model.OutputBound,
            LedgerAccounting.Rate(model.InputPerMillion),
            LedgerAccounting.Rate(model.OutputPerMillion));
}
