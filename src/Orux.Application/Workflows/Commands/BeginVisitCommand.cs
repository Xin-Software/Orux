using static Orux.Application.Runs.RunFacts;

namespace Orux.Application.Workflows.Commands;

internal sealed record BeginVisitCommand(
    string Run,
    string Visit,
    WorkflowRow Row)
    : ICommand<int>;

internal sealed class BeginVisitHandler(
    IActivityStore activities,
    IExecutionChanges changes)
    : ISyncCommandHandler<BeginVisitCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(BeginVisitCommand message, CancellationToken cancellation)
    {
        activities.BeginVisit(
            message.Run,
            message.Visit,
            message.Row.Id,
            message.Row.Title,
            Now());
        changes.Changed(message.Run);
        return Result<int>.Success(Convert.ToInt32(
            activities.GetNumberByVisit(message.Visit)));
    }
}
