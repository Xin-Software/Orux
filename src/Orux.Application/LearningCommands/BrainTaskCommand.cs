using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Application.LearningCommands;

internal sealed record BrainTaskCommand(
    BrainReceipt Item,
    JsonObject Request)
    : ICommand<object>;

internal sealed class BrainTaskHandler(EffortHistoryReader effortReader,
    EffortHistory ledger)
    : ISyncCommandHandler<BrainTaskCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(BrainTaskCommand message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        JsonObject request = message.Request;
        if (!effortReader.CanCompareEffort(item))
            throw new ApiError(409, "brain_changed");
        string? id = (string?)request["id"];
        if (id == null)
        {
            if (request.Any(field => field.Key != "search"))
                throw new ApiError(422, "task_id_required");
            return Result<object>.Success(
                ledger.SearchTasks(item, (string?)request["search"] ?? ""));
        }
        string task = Fields.Key(id);
        if (request.Count > 1)
            ledger.TrackTask(item, task, request);
        return Result<object>.Success(ledger.TaskSamples("", task));
    }
}
