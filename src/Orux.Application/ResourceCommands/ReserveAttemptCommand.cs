using static Orux.Application.Ledger.LedgerAccounting;
using Orux.Core;

namespace Orux.Application.ResourceCommands;

internal sealed record ReserveAttemptCommand(
    string Run,
    int InputCap,
    OutputLimit Output,
    IReadOnlyList<PromptPart>? Prompt,
    bool AllowReduction)
    : ICommand<ModelReservation>;

internal sealed class ReserveAttemptHandler(
    Catalog catalog,
    UsageTables usageTables,
    LedgerStorage writer,
    LedgerAccounting ledger)
    : ICommandHandler<ReserveAttemptCommand, ModelReservation>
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
        (string? provider, string? model) = ledger.ReadModelBinding(run, visit);
        BudgetModel? tariff = null;
        long period = 0;
        if (ledger.Limits.Weekly is { } policy)
        {
            if (policy.Operating && !ledger.AdmitOperating(run))
                throw new InvalidOperationException(BudgetPolicy.HeldReason);
            (period, tariff, output) = ledger.Authorize(
                policy,
                provider,
                model,
                output);
            inputCap = tariff.InputBound;
        }
        OutputLimit effective = ledger.CheckReservation(
            run,
            inputCap,
            output,
            message.AllowReduction);
        usageTables.Attempts.InsertReserveAttempt(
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
        ledger.RecordWindow(run, visit, id, output);
        if (tariff != null)
            usageTables.WeeklyCharges.InsertReserveAttempt(
                id,
                period,
                tariff.PriceVersion,
                Rate(tariff.InputPerMillion),
                Rate(tariff.OutputPerMillion));
        if (ledger.Limits.Weekly is { Operating: true } terms)
            usageTables.OperatingPeriods.InsertReserveAttempt(
                period,
                terms.OperatingTokens,
                (long?)(terms.OperatingGbp * Scale));
        ledger.CaptureModelEvidence(id, "request", prompt);
        ledger.ComparePrompt(id, run, provider, model, prompt);
        ledger.TraceRecall(run, id, prompt);
        writer.SharedCallBudgetChanged(run);
        return Result<ModelReservation>.Success(new ModelReservation(id, effective));
    }
}
