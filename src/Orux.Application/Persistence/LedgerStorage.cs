namespace Orux.Application.Persistence;

/// <summary>Groups the storage contracts that share one transaction and change tracker.</summary>
public abstract class LedgerStorage : ILedgerReader
{
    /// <summary>Gets the brain.</summary>
    public abstract IBrainStore Brain { get; }
    /// <summary>Gets the checkpoint.</summary>
    public abstract ICheckpointStore Checkpoint { get; }
    /// <summary>Gets the context.</summary>
    public abstract IContextStore Context { get; }
    /// <summary>Gets the conversation.</summary>
    public abstract IConversationStore Conversation { get; }
    /// <summary>Gets the discovery.</summary>
    public abstract IDiscoveryStore Discovery { get; }
    /// <summary>Gets the dispatch.</summary>
    public abstract IDispatchStore Dispatch { get; }
    /// <summary>Gets the document.</summary>
    public abstract IDocumentStore Document { get; }
    /// <summary>Gets the execution.</summary>
    public abstract IExecutionStore Execution { get; }
    /// <summary>Gets the grant.</summary>
    public abstract IGrantStore Grant { get; }
    /// <summary>Gets the memory.</summary>
    public abstract IMemoryStore Memory { get; }
    /// <summary>Gets the visible operator notes.</summary>
    public abstract IMemoryReader Notes { get; }
    /// <summary>Gets the promise.</summary>
    public abstract IPromiseStore Promise { get; }
    /// <summary>Gets the relationship.</summary>
    public abstract IRelationshipStore Relationship { get; }
    /// <summary>Gets the session.</summary>
    public abstract ISessionStateStore Session { get; }
    /// <summary>Gets the task.</summary>
    public abstract ITaskStore Task { get; }
    /// <summary>Gets the usage.</summary>
    public abstract IUsageStore Usage { get; }
    /// <summary>Gets the workflow.</summary>
    public abstract IWorkflowStore Workflow { get; }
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
        foreach (string parent in Execution.ChildProjectionChanged(run))
            Changed(parent);
    }
    /// <summary>Returns descendant projection changed for ledger storage.</summary>
    public void DescendantProjectionChanged(string run)
    {
        Changed(run);
        foreach (string ancestor in Execution.DescendantProjectionChanged(run))
            Changed(ancestor);
    }
    // A session page can already be watching a later queued run.
    /// <summary>Returns session queue changed for ledger storage.</summary>
    public void SessionQueueChanged(string run)
    {
        foreach (string waiting in Execution.SessionQueueChanged(run))
            Changed(waiting);
    }

    /// <summary>Returns budget root for ledger storage.</summary>
    public string BudgetRoot(string run) =>
        Execution.ReadBudgetRoot(run) as string ?? run;

    /// <summary>Returns shared call budget changed for ledger storage.</summary>
    public void SharedCallBudgetChanged(string run)
    {
        // execution/metrics exposes root-budget remaining calls even on sibling executions.
        string root = BudgetRoot(run);
        Changed(root);
        Changed(run);
        foreach (string member in Execution.SharedCallBudgetChanged(root))
            Changed(member);
    }
}
