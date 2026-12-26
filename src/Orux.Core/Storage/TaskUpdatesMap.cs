namespace Orux.Core.Storage;

internal abstract class TaskUpdatesMap
{
    internal sealed class TaskSamplesRow
    {
        internal long Seq { get; init; }
        internal long Created { get; init; }
        internal string Record { get; init; } = null!;
    }

    internal sealed class TaskObjectiveTaskSamplesRow
    {
        internal string Task { get; init; } = null!;
        internal string Objective { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal abstract object? ReadTrackTask(string task);
    internal abstract List<TaskSamplesRow> TaskSamples(string tId);
    internal abstract List<TaskObjectiveTaskSamplesRow> TaskSamplesTask(
        string? task,
        string query);
    internal abstract int InsertTrackTask(string task, string eventArg, string? run, string record);
}
