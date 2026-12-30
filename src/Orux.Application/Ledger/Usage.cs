using System.Text.Json;
using Orux.Core;
namespace Orux.Application.Ledger;

internal sealed partial class LedgerAccounting(
    ICommitActions commits,
    IBrainReader brainData,
    IDiscoveryReader discoveryData,
    IExecutionStore executionData,
    IUsageStore usageData,
    ExecutionLimits limits,
    Catalog catalog,
    EvidencePolicy evidencePolicy,
    TimeProvider clock,
    WorkflowPolicy workflowPolicy)
{
    /// <summary>Gets the execution limits for the current policy.</summary>
    public ExecutionLimits Limits { get; } = limits;

    internal void CaptureModelEvidence(
        string attempt,
        string direction,
        IReadOnlyList<PromptPart>? parts)
    {
        JsonElement? original = evidencePolicy.Capture && parts != null
            ? JsonSerializer.SerializeToElement(parts, JsonSerializerOptions.Web)
            : (JsonElement?)null;
        CapturedEvidence evidence = EvidenceCapture.Capture(
            evidencePolicy.Capture,
            catalog.Secrets,
            original);
        usageData.CaptureModelEvidence(
            attempt,
            direction,
            evidence.Availability,
            evidence.Body);
    }

    /// <inheritdoc />
    public Usage UsageForRun(
        string run,
        bool inclusive = false) => usageData.UsageForRun(
            run,
            inclusive);

    internal (string? Provider, string? Model) ReadModelBinding(string run, string? visit)
    {
        string? binding =
            executionData.ReadModelBinding(visit, run);
        JsonElement? configuration = binding == null
            ? (JsonElement?)null
            : JsonSerializer.Deserialize<JsonElement>(binding);
        string? Setting(string key) => configuration is { } value && value.TryGetProperty(
            key,
            out JsonElement property)
                && property.ValueKind == JsonValueKind.String ? property.GetString() : null;
        return (Setting("provider"), Setting("model"));
    }

    internal OutputLimit CheckReservation(
        string run,
        int inputCap,
        OutputLimit output,
        bool allowReduction)
    {
        string root = executionData.BudgetRoot(run);
        if (!workflowPolicy.InvocationPolicyCurrent(run))
            throw new InvalidOperationException("invocation_authority_changed");
        Usage used = UsageForRun(root, true);
        if (!OperationScope.CanAdmit(
            run,
            executionData.GetStateById(run)) || inputCap < 1
                || output.Tokens < 1)
            throw new InvalidOperationException("provider_budget_unavailable");
        CheckUnsettledAttempts(run, root);
        CheckDiscoveryBudget(root);
        if (used.Calls >= Limits.Calls)
            throw new InvalidOperationException("provider_call_limit");
        if (Limits.CumulativeInput == null && Limits.CumulativeOutput == null)
            return output;
        (long chargedInput, long chargedOutput) = usageData.CheckReservation(
                                root,
                                Limits.ReuseSettledReservations)
                                    .Select(r => (r.Used, r.Reserved)).Single();
        if (chargedInput + inputCap > Limits.CumulativeInput)
            throw new InvalidOperationException("input_budget_limit");
        if (Limits.CumulativeOutput is not { } budget)
            return output;
        long remaining = budget - chargedOutput;
        if (remaining <= 0 || (!allowReduction && output.Tokens > remaining))
            throw new InvalidOperationException("output_budget_limit");
        return output.Narrow((int)remaining, "execution");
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

public sealed partial class LedgerExecutionRecords
{
    /// <summary>Returns available request or response evidence for a model attempt.</summary>
    public ModelValueEvidence ModelEvidence(
        string owner,
        string run,
        string attempt,
        string direction) =>
        queries.Get<ModelEvidenceQuery, ModelValueEvidence>(
            new ModelEvidenceQuery(owner, run, attempt, direction)).Require();

    /// <summary>Checks whether the run has any model attempts.</summary>
    public bool HasAttempts(string run) =>
        queries.Get<HasAttemptsQuery, bool>(
            new HasAttemptsQuery(run)).Require();
    /// <summary>Checks whether the run has any unsettled model attempts.</summary>
    public bool HasOpenAttempt(string run) =>
        queries.Get<HasOpenAttemptQuery, bool>(
            new HasOpenAttemptQuery(run)).Require();
    /// <summary>Returns recorded model usage for a run.</summary>
    public Usage GetUsage(string owner, string run, bool inclusive = true) =>
        accounting.GetUsage(owner, run, inclusive);
    /// <summary>Reserves input and output budget for a model attempt.</summary>
    public string Reserve(string run, int inputCap, int outputCap, int? estimatedBytes = null) =>
        accounting.Reserve(run, inputCap, outputCap, estimatedBytes);
    /// <summary>Settles a model attempt and records its reported usage.</summary>
    public bool Settle(
        string run,
        string attempt,
        long? input,
        long? output,
        long? cached = null,
        long? reasoning = null,
        double? elapsedMs = null,
        string? finish = null,
        bool estimatedInput = false) =>
        accounting.Settle(
            run,
            attempt,
            input,
            output,
            cached,
            reasoning,
            elapsedMs,
            finish,
            estimatedInput);
}
