using System.Text.Json;

namespace Orux.Application.Accounting;

internal sealed class UsageAdmission(
    IDiscoveryReader discoveryData,
    AccountingReader accountingReader,
    IActivityReader activities,
    IInvocationReader invocationData,
    IRunMetadataReader metadata,
    IUsageReader usageData,
    WorkflowPolicyReader workflowReader,
    ExecutionLimits limits)
{
    private void CheckDiscoveryBudget(string root)
    {
        if (discoveryData.DiscoveryLimit(root)
            is long limit and >= 0 && accountingReader.RecentDiscoveryRequests() >= limit)
            throw new InvalidOperationException("discovery_request_limit");
    }

    /// <summary>Gets the execution limits for the current policy.</summary>
    public ExecutionLimits Limits { get; } = limits;

    internal (string? Provider, string? Model) ReadModelBinding(string run, string? visit)
    {
        string? binding =
            activities.ReadModelBinding(visit, run);
        JsonElement? configuration = binding == null
            ? (JsonElement?)null
            : JsonSerializer.Deserialize<JsonElement>(binding);
        string? Setting(string key) => configuration is { } value && value.TryGetProperty(
            key,
            out JsonElement property)
                && property.ValueKind == JsonValueKind.String ? property.GetString() : null;
        return (Setting("provider"), Setting("model"));
    }

    internal bool HasSpareCall(string run)
    {
        string root = invocationData.BudgetRoot(run);
        Usage used = accountingReader.UsageForRun(root, true);
        return used.Calls + 1 < Limits.Calls;
    }

    internal OutputLimit CheckReservation(
        string run,
        int inputCap,
        OutputLimit output,
        bool allowReduction)
    {
        string root = invocationData.BudgetRoot(run);
        if (!workflowReader.InvocationPolicyCurrent(run))
            throw new InvalidOperationException("invocation_authority_changed");
        Usage used = accountingReader.UsageForRun(root, true);
        if (!OperationScope.CanAdmit(
            run,
            metadata.GetStateById(run)) || inputCap < 1
                || output.Tokens < 1)
            throw new InvalidOperationException("provider_budget_unavailable");
        CheckUnsettledAttempts(run, root);
        CheckDiscoveryBudget(root);
        if (used.Calls >= Limits.Calls)
            throw new InvalidOperationException("provider_call_limit");
        if (Limits.CumulativeInput == null && Limits.CumulativeOutput == null)
            return output;
        CheckReservationProjection charge =
            usageData.CheckReservation(root, Limits.ReuseSettledReservations).Single();
        int? ceiling = UsageAttempt.OutputCeiling(
            Limits.CumulativeInput,
            Limits.CumulativeOutput,
            charge.Used,
            charge.Reserved,
            inputCap,
            output.Tokens,
            allowReduction);
        return output.Narrow(ceiling, "execution");
    }

    private void CheckUnsettledAttempts(string run, string root)
    {
        List<(string State, string? Visit)> unsettled =
            usageData.CheckUnsettledAttempts(run)
                .Select(r => (State: r.State, Visit: r.Visit)).ToList();
        if (unsettled.Any(
            a => a.State != "reserved" || !OperationScope.Allows(run)
                || !OperationScope.OtherActive(run, a.Visit))
                    || usageData.HasUnsettledAttempts(root))
            throw new InvalidOperationException("usage_uncertain");
    }
}
