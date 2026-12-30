using Orux.Core;
using static Orux.Application.Ledger.ConversationAttention;
using static Orux.Application.Ledger.LedgerToolOperations;
using static Orux.Application.Ledger.WorkflowCalls;

namespace Orux.Application.Ledger;

internal sealed class ShellRequests(
    IBrainReader brainData,
    ICommandBus commands,
    IDispatchStore dispatchData,
    IExecutionStore executionData,
    IQueryBus queries,
    ILedgerSynchronization synchronization,
    BrainProfiles Profiles,
    DocumentLibrary Documents,
    DelegatedTasks DelegatedTasks,
    LocalCallAdmission localCallAdmission,
    ResourceAccess resourceAccess)
{
    internal object Request(ShellCaller caller, IShellRequest request)
    {
        lock (synchronization.Sync)
        {
            BrainConfig config = brainData.RequireBrain();
            (string run, string call) = caller;
            if (!config.Enabled || !localCallAdmission.OperationAdmitted(run)
                || Profiles.CommandProfile(run) == null
                || !dispatchData.HasShellIntent(run, call, config.Active.SessionId))
                throw Denied();
            resourceAccess.DemandResource(run, "tool", BuiltInTools.Shell);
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
}
