namespace Orux.Application.Resources.Commands;

internal sealed record RecordModelResponseCommand(
    string Run,
    string Attempt,
    IReadOnlyList<PromptPart> Response)
    : ICommand<int>;

internal sealed class RecordModelResponseHandler(
    IUsageStore usageStore,
    IExecutionChanges changes,
    ModelEvidenceCapture ledger)
    : ISyncCommandHandler<RecordModelResponseCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RecordModelResponseCommand message, CancellationToken cancellation)
    {
        string attempt = message.Attempt;
        if (!usageStore.HasModelEvidence(message.Run, attempt))
            throw new InvalidOperationException("unknown_attempt");
        ledger.CaptureModelEvidence(attempt, "response", message.Response);
        ledger.RecordProposals(attempt, message.Response);
        changes.Changed(message.Run);
        return Result<int>.Success(0);
    }
}

/// <summary>Dispatches RecordModelResponse requests.</summary>
public static class RecordModelResponseCommandExtensions
{
    /// <summary>Executes the RecordModelResponse operation.</summary>
    public static void RecordModelResponse(
        this ICommandBus commands,
        string run,
        string attempt,
        IReadOnlyList<PromptPart> response) =>
            _ = commands.Send<RecordModelResponseCommand, int>(
            new RecordModelResponseCommand(run, attempt, response)).Require();
}
