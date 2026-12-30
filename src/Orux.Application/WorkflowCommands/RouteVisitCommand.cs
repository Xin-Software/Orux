using Orux.Core;

namespace Orux.Application.WorkflowCommands;

internal sealed record RouteVisitCommand(
    string Run,
    string Visit,
    WorkflowRow Row,
    WorkflowRoute[] Routes,
    CapturedEvidence Evidence)
    : ICommand<int>;

internal sealed class RouteVisitHandler(
    OccurrenceRecords occurrenceRecords,
    ResourceGrants resourceGrants,
    IExecutionChanges changes,
    BlockMutations blockMutations)
    : ISyncCommandHandler<RouteVisitCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RouteVisitCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string visit = message.Visit;
        foreach (WorkflowRoute route in message.Routes)
        {
            blockMutations.WriteEvidence(visit, "output", route.Id, message.Evidence, "success");
            if (route.To == "$finish")
                blockMutations.SetReplyCore(run, visit, message.Row.Outcome);
            else
                resourceGrants.RouteGrants(run, message.Row.Id, route.To!, route.Grants);
            occurrenceRecords.RecordOccurrenceSemantics(
                run,
                visit,
                "block.routed",
                new { exit = route.Id });
        }
        changes.Changed(run);
        return Result<int>.Success(0);
    }
}
