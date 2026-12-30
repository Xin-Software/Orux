using Orux.Core;
using static Orux.Application.ToolExecution.ToolOperations;

namespace Orux.Application.RunManagement;

internal sealed class ChildAdmission(
    ICommitActions commits,
    IBrainStore brainData,
    IContextReader contextData,
    IExecutionStore executionData,
    IPromiseStore promiseData,
    BrainProfiles Profiles,
    BudgetPolicy Budget,
    Catalog Catalog,
    ISessionStateStore checkouts,
    RunSignals runSignals,
    SessionDelegation sessionDelegation,
    WorkflowSubscriptions workflowSubscriptions,
    SessionsReader sessionsReader,
    SessionContexts sessionContexts,
    SessionManagement sessionManagement)
{
    private void StartTask(string parent, string child, TaskPermit permit)
    {
        workflowSubscriptions.SubscribeInitiator(parent, child);
        string? id = permit.Environment == ":inherit"
            ? ":" + Profiles.CurrentProfile(brainData.RequireBrain().Active)
                : permit.Environment;
        bool special = id is ":host" or ":sandbox";
        executionData.StartTask(child);
        sessionDelegation.DelegateSession(
            "local",
            parent,
            child,
            child,
            new("task-" + child, special ? null : id, Delegate: true),
            special ? id![1..] : null);
        if (permit.Expired)
            throw Denied();
        commits.AfterCommit(runSignals.Wake);
    }

    internal void AssignChildContext(
        string owner,
        string parent,
        Run child,
        string root,
        WorkflowCall call,
        bool tools,
        (string Run, string Block, string Visit)? block,
        TaskPermit? permit)
    {
        if (permit != null)
        {
            StartTask(parent, child.RunId, permit);
            Budget.QueueObjective(child.RunId, child.WorkflowVersion);
            promiseData.BindForecast(parent, call.Key, child.RunId, permit.CommandCall);
            return;
        }
        WorkflowRow? row =
            block?.Run == parent
                ? Catalog
                    .DesignFor(executionData.GetVersionById(parent)!)
                    ?.Rows.Single(r => r.Id == block.Value.Block)
                : null;
        ChildSession? selection = row?.ChildSessions?.GetValueOrDefault(call.Binding);
        bool independent = row?.Kind == "Delegate workflow" || selection?.Delegate == true;
        if (independent)
        {
            promiseData.BindForecast(parent, null, child.RunId);
            workflowSubscriptions.SubscribeInitiator(parent, child.RunId);
            root = child.RunId;
            executionData.SetChildContext(root);
            Budget.QueueObjective(child.RunId, child.WorkflowVersion);
            commits.AfterCommit(runSignals.Wake);
        }
        SaveSelection(child.RunId, call, tools && selection != null);
        if (selection != null)
            sessionDelegation.DelegateSession(
                owner,
                parent,
                child.RunId,
                root,
                selection.Resolve(call.Delegation));
        else if (independent)
        {
            string session = sessionManagement.NewSession(owner, "", null, null, null).SessionId;
            executionData.AssignSession(root, session);
            checkouts.RequestCheckout(root, session);
        }
        else if (contextData.HasId(parent))
        {
            sessionContexts.Derive(child.RunId, sessionsReader.ContextId(parent));
            sessionContexts.Declare(child.RunId);
        }
    }

    private void SaveSelection(string child, WorkflowCall call, bool expected)
    {
        if (call.Delegation is { } metadata)
        {
            if (!expected)
                throw new InvalidDataException("unexpected_delegation");
            Catalog.Secrets.Reject(metadata.GetRawText());
            executionData.SaveSelection(child, metadata.GetRawText());
        }
    }
}
