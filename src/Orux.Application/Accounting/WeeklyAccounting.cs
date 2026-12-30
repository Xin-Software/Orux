using Orux.Core;

namespace Orux.Application.Accounting;

public sealed partial class BudgetPolicy
{
    internal long WeeklyReset() => accountingReader.Period() + 604800;
    internal bool WeeklyAvailable() => queries.Get<WeeklyAvailableQuery, bool>(
        new WeeklyAvailableQuery()).Require();
    /// <summary>Returns usage for the week.</summary>
    public object WeeklyUsage() => queries.Get<BudgetQuery, object>(
        new BudgetQuery()).Require();

    /// <summary>Checks the recorded usage.</summary>
    public object VerifyUsage(string attempt, long input, long output) =>
        commands.Send<VerifyUsageCommand, object>(
            new VerifyUsageCommand(attempt, input, output)).Require();
}

internal static class Allowance
{
    internal static long? Tokens(this Balance b, WeeklyBudget p) => b.Tokens(p.Tokens);

    internal static long? Money(this Balance b, WeeklyBudget p) => b.Money(p.Gbp);

    internal static string? Restriction(this Balance b, WeeklyBudget p) =>
        b.Ceiling(p) ?? (b.AllowsNewWork(p) ? null : BudgetPolicy.HeldReason);

    internal static bool AllowsNewWork(this Balance b, WeeklyBudget p) =>
        b.AllowsNewWork(p.OperatingTokens, p.OperatingGbp);

    internal static string? Ceiling(this Balance b, WeeklyBudget p) =>
        b.Ceiling(
            p.Gbp != null || p.OperatingGbp != null,
            p.Models!.Any(m => b.Available(m, p) > 0));

    internal static int Available(this Balance b, BudgetModel model, WeeklyBudget p) =>
        b.Available(
            p.Tokens,
            p.Gbp,
            model.InputBound,
            model.OutputBound,
            WeeklyAuthorization.Rate(model.InputPerMillion),
            WeeklyAuthorization.Rate(model.OutputPerMillion));
}
