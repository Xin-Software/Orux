namespace Orux.Application.Runs.Commands;

/// <summary>Requests cancellation of a run.</summary>
public sealed record CancelRunCommand(string Owner, string Id) : ICommand<Run>;

internal sealed class CancelRunHandler(IRunStore store, IRunReader reader, IEventSink events)
    : ISyncCommandHandler<CancelRunCommand, Run>
{
    /// <inheritdoc />
    public Result<Run> Handle(CancelRunCommand message, CancellationToken cancellation)
    {
        if (string.IsNullOrWhiteSpace(message.Owner))
            return Result<Run>.Failure(new RequestError(404, "unknown_run"));
        Domain.Runs.Run? run = store.Load(message.Owner, message.Id);
        if (run == null)
            return Result<Run>.Failure(new RequestError(404, "unknown_run"));

        if (run.Cancel() is { } changed)
        {
            store.Save(run);
            events.Raise(changed);
        }
        if (run.State == "cancelling")
            events.Raise(new SignalCancellation(run.Id));
        return Result<Run>.Success(reader.Get(run.Owner, run.Id)
            ?? throw new InvalidOperationException("Missing run after cancellation."));
    }
}

internal sealed record SignalCancellation(string Id) : DomainEvent;

internal sealed class CancelInteractionsHandler(ExecutionLifecycle lifecycle)
    : ISyncEventHandler<RunCancellation>
{
    /// <inheritdoc />
    public Result<Unit> Handle(RunCancellation item, CancellationToken cancellation)
    {
        lifecycle.AfterChange(item.Id, item.State);
        lifecycle.CloseInteraction(item.Id, "cancelled");
        return Result<Unit>.Success(default);
    }
}

internal sealed class SignalCancellationHandler(ExecutionLifecycle lifecycle)
    : ISyncEventHandler<SignalCancellation>
{
    /// <inheritdoc />
    public Result<Unit> Handle(SignalCancellation item, CancellationToken cancellation)
    {
        lifecycle.SignalAfterCommit(item.Id);
        return Result<Unit>.Success(default);
    }
}
