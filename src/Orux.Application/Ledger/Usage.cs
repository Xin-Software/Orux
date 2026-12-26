using System.Text.Json;
using Orux.Core;
namespace Orux.Application.Ledger;

internal sealed partial class LedgerAccounting(
    LedgerSession writer,
    ExecutionLimits limits,
    Func<string, bool> policyCurrent,
    Catalog catalog,
    bool captureEvidence,
    TimeProvider clock) : IResourceAccounting
{
    /// <summary>Gets the execution limits for the current policy.</summary>
    public ExecutionLimits Limits { get; } = limits;
    public void SetReason(string run, string reason) =>
        _ = writer.Commands.Send<SetReasonCommand, int>(
            new SetReasonCommand(run, reason)).Value;

    public void RecordRefusal(
        string run,
        string reason,
        int limit,
        int requested,
        string unit) => _ = writer.Commands.Send<RecordRefusalCommand, int>(
            new RecordRefusalCommand(run, reason, limit, requested, unit, 0)).Value;

    public void RecordCompaction(
        string run,
        int omittedMessages,
        int beforeBytes,
        int afterBytes) => _ = writer.Commands.Send<RecordCompactionCommand, int>(
            new RecordCompactionCommand(run, omittedMessages, beforeBytes, afterBytes)).Value;

    public void RecordModelResponse(
        string run,
        string attempt,
        IReadOnlyList<PromptPart> response) =>
            _ = writer.Commands.Send<RecordModelResponseCommand, int>(
            new RecordModelResponseCommand(run, attempt, response)).Value;

    internal void CaptureModelEvidence(
        string attempt,
        string direction,
        IReadOnlyList<PromptPart>? parts)
    {
        JsonElement? original = captureEvidence && parts != null
            ? JsonSerializer.SerializeToElement(parts, JsonSerializerOptions.Web)
            : (JsonElement?)null;
        CapturedEvidence evidence = EvidenceCapture.Capture(
            captureEvidence,
            catalog.Secrets,
            original);
        writer.Usage.ModelEvidence.InsertCaptureModelEvidence(
            attempt,
            direction,
            evidence.Availability,
            evidence.Body);
    }

    public Usage GetUsage(string owner, string run, bool inclusive = true) =>
        writer.Queries.Get<GetUsageQuery, Usage>(
            new GetUsageQuery(owner, run, inclusive)).Value;

    public bool HasAttempts(string run) =>
        writer.Queries.Get<HasAttemptsQuery, bool>(
            new HasAttemptsQuery(run)).Value;

    public bool HasOpenAttempt(string run) =>
        writer.Queries.Get<HasOpenAttemptQuery, bool>(
            new HasOpenAttemptQuery(run)).Value;

    internal Usage UsageForRun(
        string run,
        bool inclusive = false) => writer.Usage.Attempts.UsageForRun(
            run,
            inclusive).Select(r => new Usage(
                r.Calls,
                r.ReservedInput,
                r.ReservedOutput,
                r.ReportedInput,
                r.ReportedOutput,
                r.Unsettled,
                r.ReportedCachedInput,
                r.ReportedReasoning)).Single();

    public string Reserve(
        string run,
        int inputCap,
        int outputCap,
        int? estimatedBytes = null,
        IReadOnlyList<PromptPart>? prompt = null) =>
             writer.Commands.Send<ReserveAttemptCommand, ModelReservation>(
                 new ReserveAttemptCommand(
                     run,
                     inputCap,
                     new(outputCap, "fixed"),
                     prompt,
                     false)).Value.Attempt;

    public ModelReservation ReserveModel(
        string run,
        int inputCap,
        OutputLimit output,
        IReadOnlyList<PromptPart>? prompt = null) =>
             writer.Commands.Send<ReserveAttemptCommand, ModelReservation>(
                 new ReserveAttemptCommand(run, inputCap, output, prompt, true)).Value;

    internal (string? Provider, string? Model) ReadModelBinding(string run, string? visit)
    {
        string? binding =
            writer.Execution.ActivityOccurrences.ReadModelBinding(visit, run) as string;
        JsonElement? configuration = binding == null
            ? (JsonElement?)null
            : JsonSerializer.Deserialize<JsonElement>(binding);
        string? Setting(string key) => configuration is { } value && value.TryGetProperty(
            key,
            out JsonElement property)
                && property.ValueKind == JsonValueKind.String ? property.GetString() : null;
        return (Setting("provider"), Setting("model"));
    }

    public bool Settle(
        string run,
        string attempt,
        long? input,
        long? output,
        long? cached = null,
        long? reasoning = null,
        double? elapsedMs = null,
        string? finish = null,
        bool estimatedInput = false) => SettleReported(
            run,
            attempt,
            input,
            output,
            cached,
            reasoning,
            elapsedMs,
            finish,
            estimatedInput,
            null);

    public bool SettleReported(
        string run,
        string attempt,
        long? input,
        long? output,
        long? cached,
        long? reasoning,
        double? elapsedMs,
        string? finish,
        bool estimatedInput,
        CacheWrites? writes) =>
        writer.Commands.Send<SettleReportedCommand, bool>(
            new SettleReportedCommand(
                run,
                attempt,
                input,
                output,
                cached,
                reasoning,
                elapsedMs,
                finish,
                estimatedInput,
                writes)).Value;

    internal OutputLimit CheckReservation(
        string run,
        int inputCap,
        OutputLimit output,
        bool allowReduction)
    {
        string root = writer.BudgetRoot(run);
        if (!policyCurrent(run))
            throw new InvalidOperationException("invocation_authority_changed");
        Usage used = UsageForRun(root, true);
        if (!OperationScope.CanAdmit(
            run,
            writer.Execution.Runs.GetStateById(run) as string) || inputCap < 1
                || output.Tokens < 1)
            throw new InvalidOperationException("provider_budget_unavailable");
        CheckUnsettledAttempts(run, root);
        CheckDiscoveryBudget(root);
        if (used.Calls >= Limits.Calls)
            throw new InvalidOperationException("provider_call_limit");
        if (Limits.CumulativeInput == null && Limits.CumulativeOutput == null)
            return output;
        (long chargedInput, long chargedOutput) = writer.Usage.Attempts.CheckReservation(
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
            writer.Usage.Attempts.CheckUnsettledAttempts(run)
                .Select(r => (State: r.State, Visit: r.Visit)).ToList();
        if (unsettled.Any(
            a => a.State != "reserved" || !OperationScope.Allows(run)
                || !OperationScope.OtherActive(run, a.Visit))
                    || writer.Usage.Attempts.ReadCheckUnsettledAttempts(root) != null)
            throw new InvalidOperationException("usage_uncertain");
    }
}

internal sealed partial class LedgerExecutionRecords
{
    /// <summary>Returns available request or response evidence for a model attempt.</summary>
    public ModelValueEvidence ModelEvidence(
        string owner,
        string run,
        string attempt,
        string direction) =>
        writer.Queries.Get<ModelEvidenceQuery, ModelValueEvidence>(
            new ModelEvidenceQuery(owner, run, attempt, direction)).Value;

    internal ModelValueEvidence ReadModelEvidence(
        string owner,
        string run,
        string attempt,
        string direction)
    {
        if (direction is not ("request" or "response"))
            throw new ApiError(422, "invalid_evidence_reference");
        lock (writer.Sync)
        {
            Runs.Get(owner, run);
            if (writer.Usage.Attempts.ReadModelEvidence(run, attempt) == null)
                throw new ApiError(404, "unknown_model_invocation");
            return writer.Usage.ModelEvidence.ModelEvidence(attempt, direction)
                .Select(r => new ModelValueEvidence(
                    attempt,
                    direction,
                    r.Availability,
                    r.Parts is null ? null : JsonSerializer.Deserialize<JsonElement>(
    r.Parts!))).SingleOrDefault() ?? new(attempt, direction, "unavailable", null);
        }
    }

    /// <summary>Checks whether the run has any model attempts.</summary>
    public bool HasAttempts(string run) => accounting.HasAttempts(run);
    /// <summary>Checks whether the run has any unsettled model attempts.</summary>
    public bool HasOpenAttempt(string run) => accounting.HasOpenAttempt(run);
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
