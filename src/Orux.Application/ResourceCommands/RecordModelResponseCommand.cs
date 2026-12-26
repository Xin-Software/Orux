using Orux.Core;

namespace Orux.Application.ResourceCommands;

internal sealed record RecordModelResponseCommand(
    string Run,
    string Attempt,
    IReadOnlyList<PromptPart> Response)
    : ICommand<int>;

internal sealed class RecordModelResponseHandler(
    UsageTables usageTables,
    LedgerStorage writer,
    LedgerAccounting ledger)
    : ICommandHandler<RecordModelResponseCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RecordModelResponseCommand message, CancellationToken cancellation)
    {
        string attempt = message.Attempt;
        if (usageTables.Attempts.ReadModelEvidence(message.Run, attempt) == null)
            throw new InvalidOperationException("unknown_attempt");
        ledger.CaptureModelEvidence(attempt, "response", message.Response);
        ledger.RecordProposals(attempt, message.Response);
        writer.Changed(message.Run);
        return Result<int>.Success(0);
    }
}
