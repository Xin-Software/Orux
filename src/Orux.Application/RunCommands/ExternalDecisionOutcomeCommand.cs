using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.RunCommands;

internal sealed record ExternalDecisionOutcomeCommand(
    string Run,
    string Key,
    string Outcome)
    : ICommand<int>;

internal sealed class ExternalDecisionOutcomeHandler(
    IDispatchStore dispatchStore,
    IExecutionChanges changes)
    : ISyncCommandHandler<ExternalDecisionOutcomeCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(
        ExternalDecisionOutcomeCommand message,
        CancellationToken cancellation)
    {
        string run = message.Run;
        dispatchStore.RecordDecisionOutcome(
            run,
            message.Key,
            message.Outcome);
        dispatchStore.ScheduleDecisionPoll(run, Now());
        changes.Changed(run);
        return Result<int>.Success(0);
    }
}
