namespace Orux.Application.Runs.Commands;

internal sealed record ExternalDecisionIntentCommand(
    string Run,
    string Key,
    string Checkpoint,
    string Digest)
    : ICommand<(string, string?)>;

internal sealed class ExternalDecisionIntentHandler(
    IDispatchStore dispatchStore,
    IExecutionChanges changes)
    : ISyncCommandHandler<ExternalDecisionIntentCommand, (string, string?)>
{
    /// <inheritdoc />
    public Result<(string, string?)> Handle(
        ExternalDecisionIntentCommand message,
        CancellationToken cancellation)
    {
        string run = message.Run;
        string? existing = dispatchStore.PriorDecision(
            run,
            message.Key,
            message.Checkpoint,
            message.Digest);
        if (existing != null)
            return Result<(string, string?)>.Success(("", existing));
        string operation = Guid.NewGuid().ToString("N");
        if (!ExternalDecision.HasCapacity(Convert.ToInt64(
            dispatchStore.CountRunExternalDecisions(run))))
            throw new ApiError(429, "external_input_capacity");
        if (!dispatchStore.TryStartDecision(
                run,
                message.Key,
                message.Checkpoint,
                message.Digest,
                operation))
            throw new ApiError(409, "checkpoint_claimed");
        changes.Changed(run);
        return Result<(string, string?)>.Success((operation, null));
    }
}
