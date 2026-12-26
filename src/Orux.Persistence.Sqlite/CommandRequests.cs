using Orux.Application;
using Orux.Core;
using static Orux.Persistence.Sqlite.ConversationAttention;
using static Orux.Persistence.Sqlite.BrainConfiguration;
using static Orux.Persistence.Sqlite.WorkflowCalls;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteToolOperations
{
    bool ICommandRequests.CanConnect(string run) =>
        writer.Queries.Get<CanConnectQuery, bool>(
            new CanConnectQuery(run)).Value;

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
            // Materialize shell results under the live call guard.
            return request switch
            {
                ListWork work => TaskStatus(work.Offset, work.Parent, work.Key),
                ListInteractions list => TaskInteractions(list.Offset),
                ListWorkflows list => DelegatedTasks.DiscoverTasks(
                    config.Active.Version,
                    list.Offset),
                GetDocument { Revision: null } read => Documents.Personal(read.Id),
                ListPromises { Id: null } list => writer.Queries.Get<PromisesQuery, object[]>(
                    new PromisesQuery(null, list.Offset, 4)).Value,
                SearchEvidence search => writer.Queries.Get<ShellEvidenceQuery, object>(
                    new ShellEvidenceQuery(search.Text, search.Offset)).Value,
                PredictAction action => writer.Commands.Send<ForecastCommand, object>(
                    new ForecastCommand(run, call, action)).Value,
                ReportEffect report => writer.Commands.Send<ObserveEffectCommand, object>(
                    new ObserveEffectCommand(caller, report)).Value,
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

internal sealed record CanConnectQuery(string Run)
    : IQuery<bool>;

internal sealed class CanConnectHandler(
    SqliteWriteContext writer,
    SqliteToolOperations ledger)
    : QueryHandler<CanConnectQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(CanConnectQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
            return ledger.Profiles.CommandProfile(run) != null;
    }
}
