namespace Orux.Core.Storage;

internal abstract class TaskEventsMap
{
    internal sealed class ExperienceEffortRow
    {
        internal long Commands { get; init; }
        internal long NonzeroExits { get; init; }
        internal long Unsettled { get; init; }
        internal long InputTokens { get; init; }
        internal long OutputTokens { get; init; }
        internal long AfterFirstFailureTokens { get; init; }
        internal long ReviewTokens { get; init; }
        internal long DiscoveryTokens { get; init; }
        internal double ElapsedSeconds { get; init; }
        internal double ExecutionSpanSeconds { get; init; }
        internal long Stimuli { get; init; }
        internal long Requests { get; init; }
        internal bool WorkComplete { get; init; }
    }

    internal abstract List<ExperienceEffortRow> ExperienceEffort(
        string? origin,
        string reviewPrefix,
        string reconsiderPrefix,
        string? task);
    internal abstract object? GetTaskByEvent(string eventId);
    internal abstract int InsertTrackTask(string eventArg, string task);
}
