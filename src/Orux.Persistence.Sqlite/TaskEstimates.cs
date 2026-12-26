using Orux.Application;
using System.Text.Json.Nodes;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainInbox;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EffortHistory
{
    // Membership applies to the whole stimulus, including work before the first estimate.
    // Only one objective owns its cost. A conversation and a subject may span many tasks.
    internal void InitializeTasks() => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS task_events(
            event TEXT PRIMARY KEY REFERENCES brain_inbox(event),task TEXT NOT NULL);
        CREATE INDEX IF NOT EXISTS task_members ON task_events(task);
        CREATE TABLE IF NOT EXISTS task_updates(
            seq INTEGER PRIMARY KEY,task TEXT NOT NULL,event TEXT NOT NULL,
            run TEXT NOT NULL,record TEXT NOT NULL,created INTEGER NOT NULL,
            UNIQUE(run,record));
        CREATE INDEX IF NOT EXISTS task_history ON task_updates(task,seq);
        """);

    internal object BrainTask(BrainReceipt item, JsonObject request)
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

internal sealed record BrainTaskCommand(
    BrainReceipt Item,
    JsonObject Request)
    : ICommand<object>;

internal sealed class BrainTaskHandler(EffortHistory ledger)
    : CommandHandler<BrainTaskCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(BrainTaskCommand message)
    {
        BrainReceipt item = message.Item;
        JsonObject request = message.Request;
        if (!ledger.CanCompareEffort(item))
            throw new ApiError(409, "brain_changed");
        string? id = (string?)request["id"];
        if (id == null)
        {
            if (request.Any(field => field.Key != "search"))
                throw new ApiError(422, "task_id_required");
            return ledger.SearchTasks(item, (string?)request["search"] ?? "");
        }
        string task = Fields.Key(id);
        if (request.Count > 1)
            ledger.TrackTask(item, task, request);
        return ledger.TaskSamples("", task);
    }
}
