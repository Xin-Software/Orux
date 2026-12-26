using Orux.Core;

namespace Orux.Application.RunCommands;

internal sealed record ExternalDecisionIntentCommand(
    string Run,
    string Key,
    string Checkpoint,
    string Digest)
    : ICommand<(string, string?)>;

internal sealed class ExternalDecisionIntentHandler(
    DispatchTables dispatchTables,
    LedgerStorage writer,
    EventIngressStore ledger)
    : ICommandHandler<ExternalDecisionIntentCommand, (string, string?)>
{
    /// <inheritdoc />
    public Result<(string, string?)> Handle(
        ExternalDecisionIntentCommand message,
        CancellationToken cancellation)
    {
        string run = message.Run;
        string? existing = ledger.ExternalDecision(
            run,
            message.Key,
            message.Checkpoint,
            message.Digest);
        if (existing != null)
            return Result<(string, string?)>.Success(("", existing));
        string operation = Guid.NewGuid().ToString("N");
        if (Convert.ToInt64(
            dispatchTables.ExternalDecisions.CountRun(run)) >= 16)
            throw new ApiError(429, "external_input_capacity");
        if (dispatchTables.ExternalDecisions.InsertExternalDecisionIntent(
                run,
                message.Key,
                message.Checkpoint,
                message.Digest,
                operation) != 1)
            throw new ApiError(409, "checkpoint_claimed");
        writer.Changed(run);
        return Result<(string, string?)>.Success((operation, null));
    }
}
