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
            new BrainTaskCommand(item, request)).Require();
    }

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
        TrackedTask current = writer.Task.Load(task);
        if (current.CheckObjective((string?)request["objective"]) is { } error)
            throw new ApiError(error == "objective_conflict" ? 409 : 422, error);
        if (!writer.Task.Save(current, item.EventId, item.RunId, text))
            throw new ApiError(409, "task_conflict");
    }

    internal object[] TaskSamples(string query, string? task) =>
        writer.Task.TaskSamplesTask(task, query)
            .Select(r => (Id: r.Task, Objective: r.Objective, State: r.State)).ToList().Select(
                t => new
                {
                    t.Id,
                    t.Objective,
                    t.State,
                    estimates = writer.Task.TaskSamples(t.Id).Select(r => new
                    {
                        revision = r.Seq,
                        at = r.Created,
                        estimate = JsonNode.Parse(r.Record),
                    }).ToList(),
                    effort = ExperienceEffort(null, t.Id),
                }).ToArray();
}
