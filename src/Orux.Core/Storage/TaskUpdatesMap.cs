namespace Orux.Core.Storage;

/// <summary>Defines storage operations for task updates.</summary>
public abstract class TaskUpdatesMap
{
    /// <summary>Projects task samples data from task updates.</summary>
    public sealed class TaskSamplesRow
    {
        /// <summary>Gets the sequence number.</summary>
        public long Seq { get; init; }
        /// <summary>Gets the created.</summary>
        public long Created { get; init; }
        /// <summary>Gets the record.</summary>
        public string Record { get; init; } = null!;
    }

    /// <summary>Projects task objective task samples data from task updates.</summary>
    public sealed class TaskObjectiveTaskSamplesRow
    {
        /// <summary>Gets the task.</summary>
        public string Task { get; init; } = null!;
        /// <summary>Gets the objective.</summary>
        public string Objective { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
    }

    /// <summary>Reads task updates data for track task.</summary>
    public abstract object? ReadTrackTask(string task);
    /// <summary>Returns task samples for task updates.</summary>
    public abstract List<TaskSamplesRow> TaskSamples(string tId);
    /// <summary>Returns task samples task for task updates.</summary>
    public abstract List<TaskObjectiveTaskSamplesRow> TaskSamplesTask(
        string? task,
        string query);
    /// <summary>Provides insert track task operations.</summary>
    public abstract int InsertTrackTask(string task, string eventArg, string? run, string record);
}
