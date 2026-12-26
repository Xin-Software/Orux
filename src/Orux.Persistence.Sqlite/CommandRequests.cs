using Orux.Core;
using static Orux.Persistence.Sqlite.AttentionCommands;
using static Orux.Persistence.Sqlite.BrainConfiguration;
using static Orux.Persistence.Sqlite.WorkflowCalls;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ToolCommands
{
    bool ICommandRequests.CanConnect(string run)
    {
        lock (writer.Sync)
            return Profiles.CommandProfile(run) != null;
    }

    object ICommandRequests.Request(ShellCaller caller, IShellRequest request)
    {
        lock (writer.Sync)
        {
            BrainConfig config = writer.Brain.RequireBrain();
            (string run, string call) = caller;
            if (!config.Enabled || !OperationAdmitted(run) || Profiles.CommandProfile(run) == null
                || writer.Dispatch.LocalCalls.ReadRequest(run, call, config.Active.SessionId)
                    == null)
                throw Denied();
            DemandResource(run, "tool", BuiltInTools.Shell);
            var scope = new ShellScope(this, caller, config.Active.Version);
            return ExecutionRequests.Handle(scope, request);
        }
    }

    private IRecordReader Reader => Documents;

    private sealed class ShellScope(
        ToolCommands store,
        ShellCaller caller,
        string brain) : IShellScope
    {
        public IRecordReader Reader => store.Reader;
        public object Work(ListWork query) =>
            store.TaskStatus(query.Offset, query.Parent, query.Key);
        public object Interactions(ListInteractions query) => store.TaskInteractions(query.Offset);
        public object Workflows(ListWorkflows query) =>
            store.DelegatedTasks.DiscoverTasks(brain, query.Offset);
        public object Delegate(DelegateTask command) =>
            store.DelegatedTasks.AttemptTask(caller, brain, command);
        public object Observe(ReportEffect command) =>
            store.Commitments.ObserveEffect(caller, command);
        public object Predict(PredictAction command) =>
            store.Commitments.Forecast(caller.Run, caller.Call, command);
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
