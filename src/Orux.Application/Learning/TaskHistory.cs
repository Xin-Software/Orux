using System.Text.Json.Nodes;

namespace Orux.Application.Learning;

internal sealed class TaskHistory(
    ITaskReader taskData,
    EffortHistoryReader effortReader,
    ComparableEffortReader comparisons)
{
    internal object[] TaskSamples(string query, string? task) =>
        taskData.TaskSamplesTask(task, query)
            .Select(r => (Id: r.Task, Objective: r.Objective, State: r.State)).ToList().Select(
                t => new
                {
                    t.Id,
                    t.Objective,
                    t.State,
                    estimates = taskData.TaskSamples(t.Id).Select(r => new
                    {
                        revision = r.Seq,
                        at = r.Created,
                        estimate = JsonNode.Parse(r.Record),
                    }).ToList(),
                    effort = effortReader.ExperienceEffort(null, t.Id),
                }).ToArray();

    internal object[] SearchTasks(BrainReceipt item, string query)
    {
        object[] tasks = TaskSamples(query, null);
        if (string.IsNullOrWhiteSpace(query))
            return tasks;
        object? comparison = comparisons.Read(new(item, query, true, Compact: false));
        if (comparison == null)
            return tasks;
        return [.. tasks, new { comparableEffort = comparison }];
    }
}
