using Orux.Core;
using System.Text.Json.Nodes;

namespace Orux.Application.Learning;

internal sealed class TaskTracking(
    ITaskStore taskData,
    Catalog Catalog)
{
    internal void TrackTask(BrainReceipt item, string task, JsonObject request)
    {
        string text = request.ToJsonString();
        Catalog.Secrets.Reject(text);
        if (request["search"] != null || !TrackedTask.Valid(
            (string?)request["state"],
            (long?)request["tokens"],
            (long?)request["elapsedMinutes"],
            text.Length))
            throw new ApiError(422, "invalid_task");
        TrackedTask current = taskData.Load(task);
        if (current.CheckObjective((string?)request["objective"]) is { } error)
            throw new ApiError(error == "objective_conflict" ? 409 : 422, error);
        if (!taskData.Save(current, item.EventId, item.RunId, text))
            throw new ApiError(409, "task_conflict");
    }
}
