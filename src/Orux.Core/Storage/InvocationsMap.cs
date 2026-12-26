namespace Orux.Core.Storage;

internal abstract class InvocationsMap
{
    internal sealed class CancelVisitRow
    {
        internal string Child { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal sealed class InvocationsPageRow
    {
        internal string? Result { get; init; }
        internal string? Outcome { get; init; }
        internal string? Operation { get; init; }
        internal string Parent { get; init; } = null!;
        internal string Root { get; init; } = null!;
        internal string Child { get; init; } = null!;
        internal string Visit { get; init; } = null!;
        internal string CallKey { get; init; } = null!;
        internal string Binding { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal bool InvalidOutput { get; init; }
    }

    internal sealed class InvocationPolicyCurrentRow
    {
        internal string Binding { get; init; } = null!;
        internal string Contract { get; init; } = null!;
        internal string Owner { get; init; } = null!;
        internal string Parent { get; init; } = null!;
    }

    internal sealed class TraceParentRow
    {
        internal string? TraceSpan { get; init; }
        internal string Root { get; init; } = null!;
        internal string Parent { get; init; } = null!;
        internal string Visit { get; init; } = null!;
        internal int Depth { get; init; }
    }

    internal sealed class ObjectiveProgressRow
    {
        internal string Id { get; init; } = null!;
        internal string Workflow { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal sealed class TaskStatusRow
    {
        internal string? Session { get; init; }
        internal string? Outcome { get; init; }
        internal string? Interaction { get; init; }
        internal string? Focus { get; init; }
        internal string? Input { get; init; }
        internal string? ParentSession { get; init; }
        internal string Id { get; init; } = null!;
        internal string Workflow { get; init; } = null!;
        internal string Version { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal string Thread { get; init; } = null!;
        internal string Event { get; init; } = null!;
        internal string Parent { get; init; } = null!;
        internal string CallKey { get; init; } = null!;
    }

    internal sealed class TaskInteractionsRow
    {
        internal string? Title { get; init; }
        internal string? Description { get; init; }
        internal string Id { get; init; } = null!;
        internal string Question { get; init; } = null!;
        internal string Kind { get; init; } = null!;
        internal string Thread { get; init; } = null!;
    }

    internal sealed class CancelChildrenRow
    {
        internal string Child { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal abstract List<CancelChildrenRow> CancelChildren(string id);
    internal abstract List<CancelVisitRow> CancelVisit(string run, string visit);
    internal abstract List<long> ChildInvocations(string parent, long cursor, int pageLimit);
    internal abstract List<string> ChildProjectionChanged(string run);
    internal abstract List<string> DescendantProjectionChanged(string run);
    internal abstract object? GetBindingByChild(string run);
    internal abstract object? GetDepthByChild(string parent);
    internal abstract object? GetRootByChild(string parent);
    internal abstract long? HasChild(string run);
    internal abstract long? HasParent(string parent);
    internal abstract List<InvocationPolicyCurrentRow> InvocationPolicyCurrent(string run);
    internal abstract List<ObjectiveProgressRow> ObjectiveProgress(string run);
    internal abstract List<string> OutstandingDelegates(string root);
    internal abstract long? ReadAmbiguousEffects(string run);
    internal abstract long? ReadApprovedTaskSession(string run, string session);
    internal abstract long? ReadAwaitAllowance(string runId);
    internal abstract object? ReadBudgetRoot(string run);
    internal abstract object? ReadCapacityWait(string root);
    internal abstract long? ReadCheckCallLimits(string parent);
    internal abstract object? CountActiveDescendants(string root);
    internal abstract object? CountDescendants(string root);
    internal abstract object? ReadChildInvocations(string parent, string after);
    internal abstract long? ReadClaim(string runId);
    internal abstract long? ReadDelegateSession(string session, string root);
    internal abstract long? ReadExistingCall(
        string prior,
        string binding,
        string input,
        string? revision,
        string bookmark);
    internal abstract object? ReadExistingCallChild(string parent, string visit, string callKey);
    internal abstract long? ReadForecast(string run, string key);
    internal abstract long? ReadHasUnsettledChildren(string parent, string visit);
    internal abstract long? ReadHasUnsettledChildrenAncestor(string parent);
    internal abstract List<InvocationsPageRow> ReadInvocationsPage(
        string parent,
        string? visit,
        string? bookmark,
        long? after,
        int? limit);
    internal abstract long? ReadMatchesBookmark(string parent, string visit, string bookmark);
    internal abstract long? ReadMatchesBookmarkParent(string parent, string visit, string bookmark);
    internal abstract object? ReadNotifyCaller(string id);
    internal abstract object? ReadSessionRun(string run);
    internal abstract long? ReadSubscribeWorkflow(string run);
    internal abstract object? ReadTreeToolAdmissions(string ancestor);
    internal abstract long? ReadWaiting(string parent, string visit);
    internal abstract long? Ready(string parent, string visit);
    internal abstract List<string> SharedCallBudgetChanged(string root);
    internal abstract List<TaskInteractionsRow> TaskInteractions(long offset);
    internal abstract List<TaskStatusRow> TaskStatus(
        long offset,
        string workflowPrefix,
        string? parent,
        string? key);
    internal abstract List<TraceParentRow> TraceParent(string run);
    internal abstract int InsertAdmitCalls(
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
    internal abstract int UpdateArmCalls(string run, string visit);
    internal abstract int UpdateAssignChildContext(string root);
    internal abstract int UpdateCancelVisit(string run, string visit);
    internal abstract int UpdateConsume(string parent, string visit);
    internal abstract int UpdateStartTask(string child);
}
