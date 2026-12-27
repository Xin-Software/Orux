namespace Orux.Core.Storage;

/// <summary>Groups the storage contracts that share one transaction and change tracker.</summary>
public abstract class LedgerStorage
{
    /// <summary>Gets the brain.</summary>
    public abstract BrainTables Brain { get; }
    /// <summary>Gets the checkpoint.</summary>
    public abstract CheckpointTables Checkpoint { get; }
    /// <summary>Gets the context.</summary>
    public abstract ContextTables Context { get; }
    /// <summary>Gets the conversation.</summary>
    public abstract ConversationTables Conversation { get; }
    /// <summary>Gets the discovery.</summary>
    public abstract DiscoveryTables Discovery { get; }
    /// <summary>Gets the dispatch.</summary>
    public abstract DispatchTables Dispatch { get; }
    /// <summary>Gets the document.</summary>
    public abstract DocumentTables Document { get; }
    /// <summary>Gets the execution.</summary>
    public abstract ExecutionTables Execution { get; }
    /// <summary>Gets the grant.</summary>
    public abstract GrantTables Grant { get; }
    /// <summary>Gets the memory.</summary>
    public abstract MemoryTables Memory { get; }
    /// <summary>Gets the promise.</summary>
    public abstract PromiseTables Promise { get; }
    /// <summary>Gets the relationship.</summary>
    public abstract RelationshipTables Relationship { get; }
    /// <summary>Gets the session.</summary>
    public abstract SessionTables Session { get; }
    /// <summary>Gets the task.</summary>
    public abstract TaskTables Task { get; }
    /// <summary>Gets the usage.</summary>
    public abstract UsageTables Usage { get; }
    /// <summary>Gets the workflow.</summary>
    public abstract WorkflowTables Workflow { get; }
    /// <summary>Gets the sync.</summary>
    public abstract object Sync { get; }
    /// <summary>Returns changed for ledger storage.</summary>
    public abstract void Changed(string run);
    /// <summary>Returns after commit for ledger storage.</summary>
    public abstract void AfterCommit(Action action);
    /// <summary>Returns preview for ledger storage.</summary>
    public abstract void Preview(Action action);
    /// <summary>Gets the page count.</summary>
    public abstract object? PageCount { get; }
    /// <summary>Gets the free pages.</summary>
    public abstract object? FreePages { get; }
    /// <summary>Gets the page size.</summary>
    public abstract object? PageSize { get; }
    /// <summary>Gets the max pages.</summary>
    public abstract object? MaxPages { get; }

    // Only direct parents project child status/result. Descendant interactions and inclusive
    // usage are separate projections and explicitly invalidate their ancestor subscribers.
    /// <summary>Returns child projection changed for ledger storage.</summary>
    public void ChildProjectionChanged(string run)
    {
        Changed(run);
        foreach (string parent in Execution.Invocations.ChildProjectionChanged(run))
            Changed(parent);
    }
    /// <summary>Returns descendant projection changed for ledger storage.</summary>
    public void DescendantProjectionChanged(string run)
    {
        Changed(run);
        foreach (string ancestor in Execution.Invocations.DescendantProjectionChanged(run))
            Changed(ancestor);
    }
    // A session page can already be watching a later queued run.
    /// <summary>Returns session queue changed for ledger storage.</summary>
    public void SessionQueueChanged(string run)
    {
        foreach (string waiting in Execution.Runs.SessionQueueChanged(run))
            Changed(waiting);
    }

    /// <summary>Returns budget root for ledger storage.</summary>
    public string BudgetRoot(string run) =>
        Execution.Invocations.ReadBudgetRoot(run) as string ?? run;

    /// <summary>Returns shared call budget changed for ledger storage.</summary>
    public void SharedCallBudgetChanged(string run)
    {
        // execution/metrics exposes root-budget remaining calls even on sibling executions.
        string root = BudgetRoot(run);
        Changed(root);
        Changed(run);
        foreach (string member in Execution.Invocations.SharedCallBudgetChanged(root))
            Changed(member);
    }
}
