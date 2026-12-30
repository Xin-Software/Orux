using static Orux.Application.Accounting.WeeklyAuthorization;

namespace Orux.Application.Resources.Commands;

internal sealed record ReserveAttemptCommand(
    string Run,
    int InputCap,
    OutputLimit Output,
    IReadOnlyList<PromptPart>? Prompt,
    bool AllowReduction)
    : ICommand<ModelReservation>;

internal sealed class ReserveAttemptHandler(
    Catalog catalog,
    IUsageStore usageStore,
    IEventSink events,
    WeeklyAuthorization weekly,
    OperatingAllowance allowance,
    UsageAdmission admission)
    : ISyncCommandHandler<ReserveAttemptCommand, ModelReservation>
{
    /// <inheritdoc />
    public Result<ModelReservation> Handle(
        ReserveAttemptCommand message,
        CancellationToken cancellation)
    {
        string run = message.Run;
        int inputCap = message.InputCap;
        OutputLimit output = message.Output;
        IReadOnlyList<PromptPart>? prompt = message.Prompt;
        string id = Guid.NewGuid().ToString("N");
        (string Run, string Block, string Visit)? block = catalog.CurrentBlock.Value;
        string? visit = block?.Run == run ? block?.Visit : null;
        (string? provider, string? model) = admission.ReadModelBinding(run, visit);
        BudgetModel? tariff = null;
        long period = 0;
        if (admission.Limits.Weekly is { } policy)
        {
            if (policy.Operating && !allowance.AdmitOperating(run))
                throw new InvalidOperationException(BudgetPolicy.HeldReason);
            (period, tariff, output) = weekly.Authorize(
                policy,
                provider,
                model,
                output);
            inputCap = tariff.InputBound;
        }
        OutputLimit effective = admission.CheckReservation(
            run,
            inputCap,
            output,
            message.AllowReduction);
        usageStore.ReserveAttempt(
            id,
            run,
            inputCap,
            effective.Tokens ?? 0,
            block?.Run == run ? block?.Block : null,
            visit,
            DateTimeOffset.UtcNow.ToString("O"),
            provider,
            model,
            effective.Source);
        if (tariff != null)
            usageStore.ReserveWeeklyCharge(
                id,
                period,
                tariff.PriceVersion,
                Rate(tariff.InputPerMillion),
                Rate(tariff.OutputPerMillion));
        if (admission.Limits.Weekly is { Operating: true } terms)
            usageStore.RecordOperatingPeriod(
                period,
                terms.OperatingTokens,
                (long?)(terms.OperatingGbp * Scale));
        events.Raise(new AttemptReserved(id, run, visit, output, provider, model, prompt));
        return Result<ModelReservation>.Success(new ModelReservation(id, effective));
    }
}

// Retain the requested window before any cumulative limit narrows the output.
internal sealed record AttemptReserved(
    string Id,
    string Run,
    string? Visit,
    OutputLimit Output,
    string? Provider,
    string? Model,
    IReadOnlyList<PromptPart>? Prompt) : DomainEvent;

internal sealed class RecordAttemptEvidenceHandler(
    RequestWindow window,
    ModelEvidenceCapture evidence,
    PromptHistory prompts,
    RecallTracking recall,
    IExecutionChanges changes)
    : ISyncEventHandler<AttemptReserved>
{
    /// <inheritdoc />
    public Result<Unit> Handle(AttemptReserved item, CancellationToken cancellation)
    {
        window.RecordWindow(item.Run, item.Visit, item.Id, item.Output);
        evidence.CaptureModelEvidence(item.Id, "request", item.Prompt);
        prompts.ComparePrompt(item.Id, item.Run, item.Provider, item.Model, item.Prompt);
        recall.TraceRecall(item.Run, item.Id, item.Prompt);
        changes.SharedCallBudgetChanged(item.Run);
        return Result<Unit>.Success(default);
    }
}

/// <summary>Dispatches ReserveAttempt requests.</summary>
public static class ReserveAttemptCommandExtensions
{
    /// <summary>Executes the Reserve operation.</summary>
    public static string Reserve(
        this ICommandBus commands,
        string run,
        int inputCap,
        int outputCap,
        int? estimatedBytes = null,
        IReadOnlyList<PromptPart>? prompt = null) =>
             commands.Send<ReserveAttemptCommand, ModelReservation>(
                 new ReserveAttemptCommand(
                     run,
                     inputCap,
                     new(outputCap, "fixed"),
                     prompt,
                     false)).Require().Attempt;
    /// <summary>Executes the ReserveModel operation.</summary>
    public static ModelReservation ReserveModel(
        this ICommandBus commands,
        string run,
        int inputCap,
        OutputLimit output,
        IReadOnlyList<PromptPart>? prompt = null) =>
             commands.Send<ReserveAttemptCommand, ModelReservation>(
                 new ReserveAttemptCommand(run, inputCap, output, prompt, true)).Require();
}
