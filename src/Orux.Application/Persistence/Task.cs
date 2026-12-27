namespace Orux.Application.Persistence;

/// <summary>Reads task projections.</summary>
public interface ITaskReader
{
    /// <summary>Returns experience effort for task events.</summary>
    List<ExperienceEffortProjection> ExperienceEffort(
        string? origin,
        string reviewPrefix,
        string reconsiderPrefix,
        string? task);
    /// <summary>Returns task samples for task updates.</summary>
    List<TaskSamplesProjection> TaskSamples(string tId);
    /// <summary>Returns task samples task for task updates.</summary>
    List<TaskObjectiveTaskSamplesProjection> TaskSamplesTask(
        string? task,
        string query);
}

/// <summary>Persists task changes in the command transaction.</summary>
public interface ITaskStore : ITaskReader
{
    /// <summary>Reads the original task objective.</summary>
    TrackedTask Load(string task);
    /// <summary>Associates one stimulus with exactly one task and writes its update.</summary>
    bool Save(TrackedTask task, string eventId, string? run, string record);
}
