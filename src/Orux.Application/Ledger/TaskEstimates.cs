using System.Text.Json.Nodes;
using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.Ledger;

public sealed partial class EffortHistory
{
    // Membership applies to the whole stimulus, including work before the first estimate.
    // Only one objective owns its cost. A conversation and a subject may span many tasks.

    /// <summary>Returns the current brain task.</summary>
    public object BrainTask(BrainReceipt item, JsonObject request)
    {
        if (!IsOperatorEvent(item.EventId))
            throw new ApiError(403, "operator_required");
        return writer.Commands.Send<BrainTaskCommand, object>(
            new BrainTaskCommand(item, request)).Value;
    }

    internal void TrackTask(BrainReceipt item, string task, JsonObject request)
    {
        string text = request.ToJsonString();
        Catalog.Secrets.Reject(text);
        if (request["search"] != null || text.Length > 1536
            || (string?)request["state"] is not ("open" or "completed" or "abandoned"))
            throw new ApiError(422, "invalid_task");
        if ((long?)request["tokens"] is < 0 || (long?)request["elapsedMinutes"] is < 0)
            throw new ApiError(422, "invalid_task");
        string? objective = writer.Task.TaskUpdates.ReadTrackTask(task) as string;
        string? proposed = (string?)request["objective"];
        if (objective == null && string.IsNullOrWhiteSpace(proposed))
            throw new ApiError(422, "objective_required");
        if (objective != null && proposed != null && proposed != objective)
            throw new ApiError(409, "objective_conflict");
        writer.Task.TaskEvents.InsertTrackTask(item.EventId, task);
        if ((string?)writer.Task.TaskEvents.GetTaskByEvent(item.EventId) != task)
            throw new ApiError(409, "task_conflict");
        writer.Task.TaskUpdates.InsertTrackTask(task, item.EventId, item.RunId, text);
    }

    internal object[] TaskSamples(string query, string? task) =>
        writer.Task.TaskUpdates.TaskSamplesTask(task, query)
            .Select(r => (Id: r.Task, Objective: r.Objective, State: r.State)).ToList().Select(
                t => new
                {
                    t.Id,
                    t.Objective,
                    t.State,
                    estimates = writer.Task.TaskUpdates.TaskSamples(t.Id).Select(r => new
                    {
                        revision = r.Seq,
                        at = r.Created,
                        estimate = JsonNode.Parse(r.Record),
                    }).ToList(),
                    effort = ExperienceEffort(null, t.Id),
                }).ToArray();
}
