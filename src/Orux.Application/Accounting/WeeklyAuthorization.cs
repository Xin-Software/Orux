using Orux.Core;

namespace Orux.Application.Accounting;

internal sealed class WeeklyAuthorization(
    IUsageReader usageData,
    AccountingReader accountingReader)
{
    internal const long Scale = Balance.Scale;

    internal const int Week = 604800;

    internal static long Rate(decimal? value) => (long)(1000 * (value ?? 0));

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
        if (binding.PriceVersion != null && usageData.HasPriceConflict(
                                provider,
                                model,
                                binding.PriceVersion,
                                Rate(binding.InputPerMillion),
                                Rate(binding.OutputPerMillion)))
            throw new InvalidOperationException("weekly_price_version_conflict");
        Balance b = accountingReader.ReadBalance(accountingReader.Period());
        if (b.Ceiling(policy) is string reason)
            throw new InvalidOperationException(reason);
        int available = b.Available(binding, policy);
        if (available < 1)
            throw new InvalidOperationException("weekly_budget_exhausted");
        return (b.Period, binding, output.Narrow(available, "weekly"));
    }
}
