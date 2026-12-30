using static Orux.Application.Brain.BrainInbox;
using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Application.LearningCommands;

/// <summary>Finds or updates an operator task.</summary>
public sealed record BrainTaskCommand(
    BrainReceipt Item,
    JsonObject Request)
    : ICommand<object>;

internal sealed class BrainTaskHandler(
    EffortHistoryReader effortReader,
    TaskHistory history,
    TaskTracking tracking)
    : ISyncCommandHandler<BrainTaskCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(BrainTaskCommand message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        if (!IsOperatorEvent(item.EventId))
            throw new ApiError(403, "operator_required");
        JsonObject request = message.Request;
        if (!effortReader.CanCompareEffort(item))
            throw new ApiError(409, "brain_changed");
        string? id = (string?)request["id"];
        if (id == null)
        {
            if (request.Any(field => field.Key != "search"))
                throw new ApiError(422, "task_id_required");
            return Result<object>.Success(
                history.SearchTasks(item, (string?)request["search"] ?? ""));
        }
        string task = Fields.Key(id);
        if (request.Count > 1)
            tracking.TrackTask(item, task, request);
        return Result<object>.Success(history.TaskSamples("", task));
    }
}
