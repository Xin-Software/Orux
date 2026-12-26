using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore : ICommandRequests
{
    bool ICommandRequests.CanConnect(string run)
    {
        lock (writer.Sync)
            return CommandProfile(run) != null;
    }

    object ICommandRequests.Request(ShellCaller caller, IShellRequest request)
    {
        lock (writer.Sync)
        {
            BrainConfig config = RequireBrain();
            (string run, string call) = caller;
            if (!config.Enabled || !OperationAdmitted(run) || CommandProfile(run) == null
                || writer.Dispatch.LocalCalls.ReadRequest(run, call, config.Active.SessionId) == null)
                throw Denied();
            DemandResource(run, "tool", BuiltInTools.Shell);
            return new ShellHandlers(this, caller, config.Active.Version).Handle(request);
        }
    }

    private sealed class ShellHandlers(RunStore store, ShellCaller caller, string brain)
    {
        internal object Handle(IShellRequest request) => request switch
        {
            ListWork work => store.TaskStatus(work.Offset, work.Parent, work.Key),
            ListInteractions list => store.TaskInteractions(list.Offset),
            ListWorkflows list => store.DiscoverTasks(brain, list.Offset),
            IShellQuery query => store.Records.Shell(query),
            PredictAction action => store.Forecast(caller.Run, caller.Call, action.Proposal),
            DelegateTask task => store.AttemptTask(caller, brain, task),
            ReportEffect report => store.ObserveEffect(caller, report),
            _ => throw Denied(),
        };
    }

    // Only independent work descended from an operator activation is visible.
    // A subscription alone does not confer access to another execution's result.

    private object TaskInteractions(long offset) =>
        writer.Execution.Invocations.TaskInteractions(offset).Select(r => new
        {
            runId = r.Id,
            interactionId = r.Question,
            kind = r.Kind,
            title = r.Title,
            description = r.Description,
            conversationId = r.Thread,
        }).ToList();

    private object TaskStatus(long offset, string? parent, string? key) =>
        writer.Execution.Invocations.TaskStatus(offset, WorkflowPrefix, parent, key).Select(r => new
        {
            runId = r.Id,
            workflow = r.Workflow,
            version = r.Version,
            state = r.State,
            sessionId = r.Session,
            outcome = r.Outcome,
            interactionId = r.Interaction,
            conversationId = r.Thread,
            eventId = r.Event,
            contextId = r.Focus,
            parent = r.Parent,
            key = r.CallKey,
            input = r.Input,
            receipt = AcceptedTask(
                r.Id,
                r.Parent,
                r.Session!,
                r.ParentSession,
                r.Version),
        }).ToList();
}
