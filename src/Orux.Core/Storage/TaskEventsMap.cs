namespace Orux.Core.Storage;

/// <summary>Defines storage operations for task events.</summary>
public abstract class TaskEventsMap
{
    /// <summary>Projects experience effort data from task events.</summary>
    public sealed class ExperienceEffortRow
    {
        /// <summary>Gets the commands.</summary>
        public long Commands { get; init; }
        /// <summary>Gets the nonzero exits.</summary>
        public long NonzeroExits { get; init; }
        /// <summary>Gets the unsettled.</summary>
        public long Unsettled { get; init; }
        /// <summary>Gets the input tokens.</summary>
        public long InputTokens { get; init; }
        /// <summary>Gets the output tokens.</summary>
        public long OutputTokens { get; init; }
        /// <summary>Gets the after first failure tokens.</summary>
        public long AfterFirstFailureTokens { get; init; }
        /// <summary>Gets the review tokens.</summary>
        public long ReviewTokens { get; init; }
        /// <summary>Gets the discovery tokens.</summary>
        public long DiscoveryTokens { get; init; }
        /// <summary>Gets the elapsed seconds.</summary>
        public double ElapsedSeconds { get; init; }
        /// <summary>Gets the execution span seconds.</summary>
        public double ExecutionSpanSeconds { get; init; }
        /// <summary>Gets the stimuli.</summary>
        public long Stimuli { get; init; }
        /// <summary>Gets the requests.</summary>
        public long Requests { get; init; }
        /// <summary>Indicates whether work complete applies.</summary>
        public bool WorkComplete { get; init; }
    }

    /// <summary>Returns experience effort for task events.</summary>
    public abstract List<ExperienceEffortRow> ExperienceEffort(
        string? origin,
        string reviewPrefix,
        string reconsiderPrefix,
        string? task);
    /// <summary>Gets task by event.</summary>
    public abstract object? GetTaskByEvent(string eventId);
    /// <summary>Inserts task events data for track task.</summary>
    public abstract int InsertTrackTask(string eventArg, string task);
}
