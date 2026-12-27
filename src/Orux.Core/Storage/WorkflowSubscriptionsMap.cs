namespace Orux.Core.Storage;

/// <summary>Defines storage operations for workflow subscriptions.</summary>
public abstract class WorkflowSubscriptionsMap
{
    /// <summary>Projects outstanding work data from workflow subscriptions.</summary>
    public sealed class OutstandingWorkRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
    }

    /// <summary>Projects workflow subscriptions data from workflow subscriptions.</summary>
    public sealed class WorkflowSubscriptionsRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
        /// <summary>Gets the parent.</summary>
        public string Parent { get; init; } = null!;
        /// <summary>Gets the session.</summary>
        public string Session { get; init; } = null!;
        /// <summary>Gets the version.</summary>
        public string Version { get; init; } = null!;
    }

    /// <summary>Returns outstanding work for workflow subscriptions.</summary>
    public abstract List<OutstandingWorkRow> OutstandingWork(string thread);
    /// <summary>Reads workflow subscriptions data for notify subscribers.</summary>
    public abstract object? ReadNotifySubscribers(string run);
    /// <summary>Returns workflow subscriptions for workflow subscriptions.</summary>
    public abstract List<WorkflowSubscriptionsRow> WorkflowSubscriptions(
        string thread);
    /// <summary>Inserts workflow subscriptions data for subscribe initiator.</summary>
    public abstract int InsertSubscribeInitiator(string run, string eventId);
    /// <summary>Inserts workflow subscriptions data for subscribe workflow.</summary>
    public abstract int InsertSubscribeWorkflow(string run, string thread);
}
