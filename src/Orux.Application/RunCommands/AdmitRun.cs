using Orux.Core;
using Orux.Core.Messaging;

namespace Orux.Application.RunCommands;

/// <summary>Requests one root run for an owner and an idempotent submission.</summary>
public sealed record AdmitRun(string Owner, Submission Input) : ICommand<Run>;

internal sealed record RunAdmitted(Run Run, bool IsBrainActivation) : DomainEvent;

internal sealed class AdmitRunHandler(IRunStore runs, IEventSink events)
    : ICommandHandler<AdmitRun, Run>
{
    /// <inheritdoc />
    public Result<Run> Handle(AdmitRun command, CancellationToken cancellation)
    {
        (string owner, Submission input) = command;
        try
        {
            if (runs.Prior(owner, input.Key, input.Fingerprint) is { } prior)
                return Result<Run>.Success(prior);
            runs.CheckAdmission(owner, input);
            Run run = runs.InsertRun(owner, input);
            events.Add(new RunAdmitted(run, input.BrainEvent != null));
            return Result<Run>.Success(run);
        }
        catch (ApiError error)
        {
            return Result<Run>.Failure(new(error.Status, error.Message));
        }
    }
}

internal sealed class QueueObjectiveHandler(IObjectiveQueue objectives)
    : IEventHandler<RunAdmitted>
{
    /// <inheritdoc />
    public Result<Unit> Handle(RunAdmitted item, CancellationToken cancellation)
    {
        if (!item.IsBrainActivation)
            objectives.QueueObjective(item.Run);
        return Result<Unit>.Success(default);
    }
}
