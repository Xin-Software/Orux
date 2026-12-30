using static Orux.Application.Conversations.FocusSelection;
using Orux.Core;
using static Orux.Application.ToolExecution.ToolOperations;
using static Orux.Application.WorkflowExecution.WorkflowCalls;

namespace Orux.Application.ToolExecution;

internal sealed class ShellRequests(
    ShellAccess access,
    ICommandBus commands,
    IExecutionStore executionData,
    IQueryBus queries,
    ILedgerSynchronization synchronization,
    DocumentLibrary Documents,
    DelegatedTasks DelegatedTasks) : ICommandRequests
{
    public object Request(ShellCaller caller, IShellRequest request)
    {
        lock (synchronization.Sync)
        {
            BrainConfig config = access.RequireAccess(caller);
            (string run, string call) = caller;
            // Materialize shell results under the live call guard.
            return request switch
            {
                ListWork work => TaskStatus(work.Offset, work.Parent, work.Key),
                ListInteractions list => TaskInteractions(list.Offset),
                ListWorkflows list => DelegatedTasks.DiscoverTasks(
                    config.Active.Version,
                    list.Offset),
                GetDocument { Revision: null } read => Documents.Personal(read.Id),
                ListPromises { Id: null } list => queries.Get<PromisesQuery, object[]>(
                    new PromisesQuery(null, list.Offset, 4)).Require(),
                SearchEvidence search => queries.Get<ShellEvidenceQuery, object>(
                    new ShellEvidenceQuery(search.Text, search.Offset)).Require(),
                PredictAction action => commands.Send<ForecastCommand, object>(
                    new ForecastCommand(run, call, action)).Require(),
                ReportEffect report => commands.Send<ObserveEffectCommand, object>(
                    new ObserveEffectCommand(caller, report)).Require(),
                DelegateTask task => DelegatedTasks.AttemptTask(
                    caller,
                    config.Active.Version,
                    task),
                _ => throw new ApiError(403, "forbidden"),
            };
        }
    }

    // Only independent work descended from an operator activation is visible.
    // A subscription alone does not confer access to another execution's result.

    private object TaskInteractions(long offset) =>
        executionData.TaskInteractions(offset).Select(r => new
        {
            runId = r.Id,
            interactionId = r.Question,
            kind = r.Kind,
            title = r.Title,
            description = r.Description,
            conversationId = r.Thread,
        }).ToList();

    private object TaskStatus(long offset, string? parent, string? key) =>
        executionData.TaskStatus(offset, WorkflowPrefix, parent, key).Select(r => new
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
    bool ICommandRequests.CanConnect(string run) =>
        queries.Get<CanConnectQuery, bool>(
            new CanConnectQuery(run)).Require();
}

internal sealed class ShellAccess(
    IBrainReader brainData,
    IDispatchReader dispatchData,
    BrainProfiles profiles,
    LocalCallAdmission localCallAdmission,
    ResourceAccessReader resources)
{
    internal BrainConfig RequireAccess(ShellCaller caller)
    {
        BrainConfig config = brainData.RequireBrain();
        (string run, string call) = caller;
        if (!config.Enabled || !localCallAdmission.OperationAdmitted(run)
            || profiles.CommandProfile(run) == null
            || !dispatchData.HasShellIntent(run, call, config.Active.SessionId))
            throw Denied();
        resources.Read(new(run, "tool", BuiltInTools.Shell));
        return config;
    }
}
