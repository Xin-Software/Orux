using Orux.Core;

namespace Orux.Application.RunCommands;

/// <summary>Requests one root run for an owner and an idempotent submission.</summary>
public sealed record AdmitRun(string Owner, Submission Input) : ICommand<Run>;

internal sealed class AdmitRunHandler(
    RunCreation creation,
    IRunReader reader,
    IRunSessionPolicy sessions,
    IEventSink events) : ISyncCommandHandler<AdmitRun, Run>
{
    /// <inheritdoc />
    public Result<Run> Handle(AdmitRun command, CancellationToken cancellation)
    {
        (string owner, Submission input) = command;
        if (reader.Prior(owner, input.Key) is { } prior)
            return prior.Fingerprint == input.Fingerprint
                ? Result<Run>.Success(prior.Run)
                : Result<Run>.Failure(new RequestError(409, "idempotency_conflict"));
        if (creation.Capacity.Rejection is { } rejection)
            return Result<Run>.Failure(new RequestError(429, rejection));

        sessions.CheckSession(owner, input);
        Run run = creation.Insert(owner, input);
        events.Raise(new RunAdmitted(run.RunId, run.WorkflowVersion, input.BrainEvent != null));
        return Result<Run>.Success(run);
    }
}

internal sealed class QueueObjectiveHandler(IObjectiveQueue objectives)
    : ISyncEventHandler<RunAdmitted>
{
    /// <inheritdoc />
    public Result<Unit> Handle(RunAdmitted item, CancellationToken cancellation)
    {
        if (!item.IsBrainActivation)
            objectives.QueueObjective(item.Id, item.Version);
        return Result<Unit>.Success(default);
    }
}
