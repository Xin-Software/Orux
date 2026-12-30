namespace Orux.Application.Persistence;

/// <summary>Reads invocation projections.</summary>
public interface IInvocationReader
{
    /// <summary>Cancels child invocations.</summary>
    List<CancelChildrenProjection> CancelChildren(string id);
    /// <summary>Cancels the visit.</summary>
    List<CancelVisitProjection> CancelVisit(string run, string visit);
    /// <summary>Returns child invocations for invocations.</summary>
    List<long> ChildInvocations(string parent, long cursor, int pageLimit);
    /// <summary>Returns child projection changed for invocations.</summary>
    List<string> ChildProjectionChanged(string run);
    /// <summary>Returns descendant projection changed for invocations.</summary>
    List<string> DescendantProjectionChanged(string run);
    /// <summary>Gets binding by child.</summary>
    string? GetBindingByChild(string run);
    /// <summary>Gets depth by child.</summary>
    long? GetDepthByChild(string parent);
    /// <summary>Gets root by child.</summary>
    string? GetRootByChild(string parent);
    /// <summary>Checks for matching child records in invocations.</summary>
    bool HasChild(string run);
    /// <summary>Checks for matching parent records in invocations.</summary>
    bool HasParent(string parent);
    /// <summary>Returns invocation policy current for invocations.</summary>
    List<InvocationPolicyCurrentProjection> InvocationPolicyCurrent(string run);
    /// <summary>Returns objective progress for invocations.</summary>
    List<ObjectiveProgressProjection> ObjectiveProgressInvocations(string run);
    /// <summary>Returns outstanding delegates for invocations.</summary>
    List<string> OutstandingDelegates(string root);
    /// <summary>Has ambiguous effects.</summary>
    bool HasAmbiguousEffects(string run);
    /// <summary>Reads invocations data for approved task session.</summary>
    bool IsTaskSession(string run, string session);
    /// <summary>Reads invocations data for await allowance.</summary>
    bool HasExhaustedBudget(string runId);
    /// <summary>Find budget root.</summary>
    string? FindBudgetRoot(string run);
    /// <summary>Reads invocations data for capacity wait.</summary>
    string? ReadCapacityWait(string root);
    /// <summary>Reads invocations data for check call limits.</summary>
    bool HasStoppedAncestor(string parent);
    /// <summary>Counts active descendants.</summary>
    long CountActiveDescendants(string root);
    /// <summary>Counts descendants.</summary>
    long CountDescendants(string root);
    /// <summary>Reads invocations data for child invocations.</summary>
    long? ReadChildInvocations(string parent, string after);
    /// <summary>Reads invocations data for claim.</summary>
    bool HasUnconsumedCalls(string runId);
    /// <summary>Reads invocations data for delegate session.</summary>
    bool HasOutstandingDelegate(string session, string root);
    /// <summary>Has invocation.</summary>
    bool HasInvocation(
        string prior,
        string binding,
        string input,
        string? revision,
        string bookmark);
    /// <summary>Reads invocations data for existing call child.</summary>
    string? FindChild(string parent, string visit, string callKey);
    /// <summary>Reads invocations data for forecast.</summary>
    bool HasForecastCall(string run, string key);
    /// <summary>Has unsettled children.</summary>
    bool HasUnsettledChildren(string parent, string visit);
    /// <summary>Checks for unsettled descendants.</summary>
    bool HasUnsettledDescendants(string parent);
    /// <summary>Reads invocations data for invocations page.</summary>
    List<InvocationsPageProjection> ReadInvocationsPage(
        string parent,
        string? visit,
        string? bookmark,
        long? after,
        int? limit);
    /// <summary>Matches bookmark.</summary>
    bool MatchesBookmark(string parent, string visit, string bookmark);
    /// <summary>Has parent bookmark.</summary>
    bool HasParentBookmark(string parent, string visit, string bookmark);
    /// <summary>Reads invocations data for notify caller.</summary>
    string? FindCaller(string id);
    /// <summary>Reads invocations data for session run.</summary>
    string? ReadSessionRun(string run);
    /// <summary>Reads invocations data for subscribe workflow.</summary>
    bool IsIndependentInvocation(string run);
    /// <summary>Count tree tool admissions.</summary>
    long CountTreeToolAdmissions(string ancestor);
    /// <summary>Is waiting.</summary>
    bool IsWaiting(string parent, string visit);
    /// <summary>Checks for unfinished child calls for this visit.</summary>
    bool HasPendingChildren(string parent, string visit);
    /// <summary>Returns shared call budget changed for invocations.</summary>
    List<string> SharedCallBudgetChanged(string root);
    /// <summary>Returns task interactions for invocations.</summary>
    List<TaskInteractionsProjection> TaskInteractions(long offset);
    /// <summary>Returns task status for invocations.</summary>
    List<TaskStatusProjection> TaskStatus(
        long offset,
        string workflowPrefix,
        string? parent,
        string? key);
    /// <summary>Returns trace parent for invocations.</summary>
    List<TraceParentProjection> TraceParent(string run);
}

/// <summary>Persists invocation changes in the command transaction.</summary>
public interface IInvocationStore : IInvocationReader
{
    /// <summary>Admit child.</summary>
    void AdmitChild(
        string child,
        string parent,
        string root,
        int depth,
        string visit,
        string callKey,
        string binding,
        string? contract,
        string bookmark,
        bool tool,
        string? traceSpan);
    /// <summary>Arm calls.</summary>
    void ArmCalls(string run, string visit);
    /// <summary>Updates invocations data for assign child context.</summary>
    void SetChildContext(string root);
    /// <summary>Cancel invocations.</summary>
    void CancelInvocations(string run, string visit);
    /// <summary>Consume calls.</summary>
    void ConsumeCalls(string parent, string visit);
    /// <summary>Start task.</summary>
    void StartTask(string child);
}
