namespace Orux.Application.Persistence;

/// <summary>Reads workflow state projections.</summary>
public interface IWorkflowStateReader
{
    /// <summary>Returns prior mutation for mutation receipts.</summary>
    List<PriorMutationProjection> PriorMutation(string run, string visit);
    /// <summary>Returns outstanding work for workflow subscriptions.</summary>
    List<OutstandingWorkProjection> OutstandingWork(string thread);
    /// <summary>Reads workflow subscriptions data for notify subscribers.</summary>
    string? ReadNotifySubscribers(string run);
    /// <summary>Returns workflow subscriptions for workflow subscriptions.</summary>
    List<WorkflowSubscriptionsProjection> WorkflowSubscriptions(
        string thread);
    /// <summary>Reads block values data for assign typed variable.</summary>
    string? ReadAssignTypedVariable(string run, string? variableKey);
    /// <summary>Reads block values data for block value.</summary>
    string? ReadBlockValue(string run, string name);
    /// <summary>Reads block values data for existing call.</summary>
    string? ReadExistingCallBlockValues(string prior);
    /// <summary>Reads the terminal outcome selected by the workflow.</summary>
    string? ReplyOutcome(string run);
}

/// <summary>Persists workflow state changes in the command transaction.</summary>
public interface IWorkflowStateStore : IWorkflowStateReader
{
    /// <summary>Inserts mutation receipts data for assign typed variable.</summary>
    void RecordVariableMutation(
        string run,
        string visit,
        string? variable,
        string value);
    /// <summary>Subscribe initiator.</summary>
    void SubscribeInitiator(string run, string eventId);
    /// <summary>Subscribe workflow.</summary>
    void SubscribeWorkflow(string run, string thread);
    /// <summary>Inserts block values data for assign typed variable.</summary>
    void SetBlockVariable(string run, string? name, string value);
    /// <summary>Put block value.</summary>
    int PutBlockValue(string run, string name, string? value);
    /// <summary>Sets the initial value when a run has no assignment yet.</summary>
    void InitializeVariable(string run, string? name, string value);
    /// <summary>Save selection.</summary>
    void SaveSelection(string run, string value);
    /// <summary>Loads the accepted visit and its optional outcome.</summary>
    WorkflowReply? LoadReply(string run);
    /// <summary>Reserves the only reply for this run and stores its outcome.</summary>
    void SaveReply(WorkflowReply reply);
}
