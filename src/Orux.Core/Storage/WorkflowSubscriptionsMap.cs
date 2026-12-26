namespace Orux.Core.Storage;

internal abstract class WorkflowSubscriptionsMap
{
    internal sealed class OutstandingWorkRow
    {
        internal string Id { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal sealed class WorkflowSubscriptionsRow
    {
        internal string Id { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal string Parent { get; init; } = null!;
        internal string Session { get; init; } = null!;
        internal string Version { get; init; } = null!;
    }

    internal abstract List<OutstandingWorkRow> OutstandingWork(string thread);
    internal abstract object? ReadNotifySubscribers(string run);
    internal abstract List<WorkflowSubscriptionsRow> WorkflowSubscriptions(
        string thread);
    internal abstract int InsertSubscribeInitiator(string run, string eventId);
    internal abstract int InsertSubscribeWorkflow(string run, string thread);
}
