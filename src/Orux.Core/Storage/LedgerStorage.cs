namespace Orux.Core.Storage;

internal abstract class LedgerStorage
{
    internal abstract BrainTables Brain { get; }
    internal abstract CheckpointTables Checkpoint { get; }
    internal abstract ContextTables Context { get; }
    internal abstract ConversationTables Conversation { get; }
    internal abstract DiscoveryTables Discovery { get; }
    internal abstract DispatchTables Dispatch { get; }
    internal abstract DocumentTables Document { get; }
    internal abstract ExecutionTables Execution { get; }
    internal abstract GrantTables Grant { get; }
    internal abstract MemoryTables Memory { get; }
    internal abstract PromiseTables Promise { get; }
    internal abstract RelationshipTables Relationship { get; }
    internal abstract SessionTables Session { get; }
    internal abstract TaskTables Task { get; }
    internal abstract UsageTables Usage { get; }
    internal abstract WorkflowTables Workflow { get; }
    internal abstract object Sync { get; }
    internal abstract void Changed(string run);
    internal abstract void AfterCommit(Action action);
    internal abstract void Preview(Action action);
    internal abstract object? PageCount { get; }
    internal abstract object? FreePages { get; }
    internal abstract object? PageSize { get; }
    internal abstract object? MaxPages { get; }

    // Only direct parents project child status/result. Descendant interactions and inclusive
    // usage are separate projections and explicitly invalidate their ancestor subscribers.
    internal void ChildProjectionChanged(string run)
    {
        Changed(run);
        foreach (string parent in Execution.Invocations.ChildProjectionChanged(run))
            Changed(parent);
    }
    internal void DescendantProjectionChanged(string run)
    {
        Changed(run);
        foreach (string ancestor in Execution.Invocations.DescendantProjectionChanged(run))
            Changed(ancestor);
    }
    // A session page can already be watching a later queued run.
    internal void SessionQueueChanged(string run)
    {
        foreach (string waiting in Execution.Runs.SessionQueueChanged(run))
            Changed(waiting);
    }

    internal string BudgetRoot(string run) =>
        Execution.Invocations.ReadBudgetRoot(run) as string ?? run;

    internal void SharedCallBudgetChanged(string run)
    {
        // execution/metrics exposes root-budget remaining calls even on sibling executions.
        string root = BudgetRoot(run);
        Changed(root);
        Changed(run);
        foreach (string member in Execution.Invocations.SharedCallBudgetChanged(root))
            Changed(member);
    }
}
