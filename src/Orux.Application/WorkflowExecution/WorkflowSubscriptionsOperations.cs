using static Orux.Application.Conversations.FocusSelection;
using static Orux.Application.Brain.BrainInbox;
using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.WorkflowExecution;

internal sealed class WorkflowSubscriptions(
    ICommitActions commits,
    IBrainStore brainData,
    IExecutionStore executionData,
    SubjectCapture subjectCapture,
    RunSignals runSignals,
    WorkflowPolicyReader workflowReader)
{
    internal void SubscribeInitiator(string parent, string child)
    {
        if (workflowReader.FindInitiator(parent) is not { } source)
            return;
        if (!IsOperatorEvent(source.EventId))
            throw new InvalidOperationException("operator_request_required");
        subjectCapture.CaptureSubject(WorkflowPrefix + child, source.RunId);
        executionData.SubscribeInitiator(child, source.EventId);
    }

    // Both local state changes and routing retries use authoritative run and interaction records.
    internal void NotifySubscribers(string run)
    {
        if (executionData.ReadNotifySubscribers(run) == null)
            return;
        int queued = brainData.NotifySubscribers(run, Now());
        if (queued > 0)
            commits.AfterCommit(runSignals.Wake);
    }
}
