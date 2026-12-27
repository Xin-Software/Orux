namespace Orux.Core.Storage;

/// <summary>Defines storage operations for invocations.</summary>
public abstract class InvocationsMap
{
    /// <summary>Projects cancel visit data from invocations.</summary>
    public sealed class CancelVisitRow
    {
        /// <summary>Gets the child.</summary>
        public string Child { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
    }

    /// <summary>Projects invocations page data from invocations.</summary>
    public sealed class InvocationsPageRow
    {
        /// <summary>Gets the result.</summary>
        public string? Result { get; init; }
        /// <summary>Gets the outcome.</summary>
        public string? Outcome { get; init; }
        /// <summary>Gets the operation.</summary>
        public string? Operation { get; init; }
        /// <summary>Gets the parent.</summary>
        public string Parent { get; init; } = null!;
        /// <summary>Gets the root.</summary>
        public string Root { get; init; } = null!;
        /// <summary>Gets the child.</summary>
        public string Child { get; init; } = null!;
        /// <summary>Gets the visit.</summary>
        public string Visit { get; init; } = null!;
        /// <summary>Gets the call key.</summary>
        public string CallKey { get; init; } = null!;
        /// <summary>Gets the binding.</summary>
        public string Binding { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
        /// <summary>Indicates whether invalid output applies.</summary>
        public bool InvalidOutput { get; init; }
    }

    /// <summary>Projects invocation policy current data from invocations.</summary>
    public sealed class InvocationPolicyCurrentRow
    {
        /// <summary>Gets the binding.</summary>
        public string Binding { get; init; } = null!;
        /// <summary>Gets the contract.</summary>
        public string Contract { get; init; } = null!;
        /// <summary>Gets the owner.</summary>
        public string Owner { get; init; } = null!;
        /// <summary>Gets the parent.</summary>
        public string Parent { get; init; } = null!;
    }

    /// <summary>Projects trace parent data from invocations.</summary>
    public sealed class TraceParentRow
    {
        /// <summary>Gets the trace span.</summary>
        public string? TraceSpan { get; init; }
        /// <summary>Gets the root.</summary>
        public string Root { get; init; } = null!;
        /// <summary>Gets the parent.</summary>
        public string Parent { get; init; } = null!;
        /// <summary>Gets the visit.</summary>
        public string Visit { get; init; } = null!;
        /// <summary>Gets the depth.</summary>
        public int Depth { get; init; }
    }

    /// <summary>Projects objective progress data from invocations.</summary>
    public sealed class ObjectiveProgressRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the workflow.</summary>
        public string Workflow { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
    }

    /// <summary>Projects task status data from invocations.</summary>
    public sealed class TaskStatusRow
    {
        /// <summary>Gets the session.</summary>
        public string? Session { get; init; }
        /// <summary>Gets the outcome.</summary>
        public string? Outcome { get; init; }
        /// <summary>Gets the interaction.</summary>
        public string? Interaction { get; init; }
        /// <summary>Gets the focus.</summary>
        public string? Focus { get; init; }
        /// <summary>Gets the input.</summary>
        public string? Input { get; init; }
        /// <summary>Gets the parent session.</summary>
        public string? ParentSession { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the workflow.</summary>
        public string Workflow { get; init; } = null!;
        /// <summary>Gets the version.</summary>
        public string Version { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
        /// <summary>Gets the thread.</summary>
        public string Thread { get; init; } = null!;
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
        /// <summary>Gets the parent.</summary>
        public string Parent { get; init; } = null!;
        /// <summary>Gets the call key.</summary>
        public string CallKey { get; init; } = null!;
    }

    /// <summary>Projects task interactions data from invocations.</summary>
    public sealed class TaskInteractionsRow
    {
        /// <summary>Gets the title.</summary>
        public string? Title { get; init; }
        /// <summary>Gets the description.</summary>
        public string? Description { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the question.</summary>
        public string Question { get; init; } = null!;
        /// <summary>Gets the kind.</summary>
        public string Kind { get; init; } = null!;
        /// <summary>Gets the thread.</summary>
        public string Thread { get; init; } = null!;
    }

    /// <summary>Projects cancel children data from invocations.</summary>
    public sealed class CancelChildrenRow
    {
        /// <summary>Gets the child.</summary>
        public string Child { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
    }

    /// <summary>Cancels child invocations.</summary>
    public abstract List<CancelChildrenRow> CancelChildren(string id);
    /// <summary>Cancels the visit.</summary>
    public abstract List<CancelVisitRow> CancelVisit(string run, string visit);
    /// <summary>Returns child invocations for invocations.</summary>
    public abstract List<long> ChildInvocations(string parent, long cursor, int pageLimit);
    /// <summary>Returns child projection changed for invocations.</summary>
    public abstract List<string> ChildProjectionChanged(string run);
    /// <summary>Returns descendant projection changed for invocations.</summary>
    public abstract List<string> DescendantProjectionChanged(string run);
    /// <summary>Gets binding by child.</summary>
    public abstract object? GetBindingByChild(string run);
    /// <summary>Gets depth by child.</summary>
    public abstract object? GetDepthByChild(string parent);
    /// <summary>Gets root by child.</summary>
    public abstract object? GetRootByChild(string parent);
    /// <summary>Checks for matching child records in invocations.</summary>
    public abstract long? HasChild(string run);
    /// <summary>Checks for matching parent records in invocations.</summary>
    public abstract long? HasParent(string parent);
    /// <summary>Returns invocation policy current for invocations.</summary>
    public abstract List<InvocationPolicyCurrentRow> InvocationPolicyCurrent(string run);
    /// <summary>Returns objective progress for invocations.</summary>
    public abstract List<ObjectiveProgressRow> ObjectiveProgress(string run);
    /// <summary>Returns outstanding delegates for invocations.</summary>
    public abstract List<string> OutstandingDelegates(string root);
    /// <summary>Reads invocations data for ambiguous effects.</summary>
    public abstract long? ReadAmbiguousEffects(string run);
    /// <summary>Reads invocations data for approved task session.</summary>
    public abstract long? ReadApprovedTaskSession(string run, string session);
    /// <summary>Reads invocations data for await allowance.</summary>
    public abstract long? ReadAwaitAllowance(string runId);
    /// <summary>Reads invocations data for budget root.</summary>
    public abstract object? ReadBudgetRoot(string run);
    /// <summary>Reads invocations data for capacity wait.</summary>
    public abstract object? ReadCapacityWait(string root);
    /// <summary>Reads invocations data for check call limits.</summary>
    public abstract long? ReadCheckCallLimits(string parent);
    /// <summary>Counts active descendants.</summary>
    public abstract object? CountActiveDescendants(string root);
    /// <summary>Counts descendants.</summary>
    public abstract object? CountDescendants(string root);
    /// <summary>Reads invocations data for child invocations.</summary>
    public abstract object? ReadChildInvocations(string parent, string after);
    /// <summary>Reads invocations data for claim.</summary>
    public abstract long? ReadClaim(string runId);
    /// <summary>Reads invocations data for delegate session.</summary>
    public abstract long? ReadDelegateSession(string session, string root);
    /// <summary>Reads invocations data for existing call.</summary>
    public abstract long? ReadExistingCall(
        string prior,
        string binding,
        string input,
        string? revision,
        string bookmark);
    /// <summary>Reads invocations data for existing call child.</summary>
    public abstract object? ReadExistingCallChild(string parent, string visit, string callKey);
    /// <summary>Reads invocations data for forecast.</summary>
    public abstract long? ReadForecast(string run, string key);
    /// <summary>Reads invocations data for has unsettled children.</summary>
    public abstract long? ReadHasUnsettledChildren(string parent, string visit);
    /// <summary>Reads invocations data for has unsettled children ancestor.</summary>
    public abstract long? ReadHasUnsettledChildrenAncestor(string parent);
    /// <summary>Reads invocations data for invocations page.</summary>
    public abstract List<InvocationsPageRow> ReadInvocationsPage(
        string parent,
        string? visit,
        string? bookmark,
        long? after,
        int? limit);
    /// <summary>Reads invocations data for matches bookmark.</summary>
    public abstract long? ReadMatchesBookmark(string parent, string visit, string bookmark);
    /// <summary>Reads invocations data for matches bookmark parent.</summary>
    public abstract long? ReadMatchesBookmarkParent(string parent, string visit, string bookmark);
    /// <summary>Reads invocations data for notify caller.</summary>
    public abstract object? ReadNotifyCaller(string id);
    /// <summary>Reads invocations data for session run.</summary>
    public abstract object? ReadSessionRun(string run);
    /// <summary>Reads invocations data for subscribe workflow.</summary>
    public abstract long? ReadSubscribeWorkflow(string run);
    /// <summary>Reads invocations data for tree tool admissions.</summary>
    public abstract object? ReadTreeToolAdmissions(string ancestor);
    /// <summary>Reads invocations data for waiting.</summary>
    public abstract long? ReadWaiting(string parent, string visit);
    /// <summary>Returns ready for invocations.</summary>
    public abstract long? Ready(string parent, string visit);
    /// <summary>Returns shared call budget changed for invocations.</summary>
    public abstract List<string> SharedCallBudgetChanged(string root);
    /// <summary>Returns task interactions for invocations.</summary>
    public abstract List<TaskInteractionsRow> TaskInteractions(long offset);
    /// <summary>Returns task status for invocations.</summary>
    public abstract List<TaskStatusRow> TaskStatus(
        long offset,
        string workflowPrefix,
        string? parent,
        string? key);
    /// <summary>Returns trace parent for invocations.</summary>
    public abstract List<TraceParentRow> TraceParent(string run);
    /// <summary>Inserts invocations data for admit calls.</summary>
    public abstract int InsertAdmitCalls(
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
    /// <summary>Updates invocations data for arm calls.</summary>
    public abstract int UpdateArmCalls(string run, string visit);
    /// <summary>Updates invocations data for assign child context.</summary>
    public abstract int UpdateAssignChildContext(string root);
    /// <summary>Updates invocations data for cancel visit.</summary>
    public abstract int UpdateCancelVisit(string run, string visit);
    /// <summary>Updates invocations data for consume.</summary>
    public abstract int UpdateConsume(string parent, string visit);
    /// <summary>Updates invocations data for start task.</summary>
    public abstract int UpdateStartTask(string child);
}
