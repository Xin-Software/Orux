namespace Orux.Persistence.Sqlite;

internal sealed class ExecutionChanges(
    IInvocationReader invocationData,
    IRunMetadataReader metadata,
    SqliteWriteContext writer) : IExecutionChanges
{
    public void Changed(string run) => writer.Changed(run);

    // Only direct parents project child status/result. Descendant interactions and inclusive
    // usage are separate projections and explicitly invalidate their ancestor subscribers.
    /// <inheritdoc />
    public void ChildProjectionChanged(string run)
    {
        Changed(run);
        foreach (string parent in invocationData.ChildProjectionChanged(run))
            Changed(parent);
    }
    /// <inheritdoc />
    public void DescendantProjectionChanged(string run)
    {
        Changed(run);
        foreach (string ancestor in invocationData.DescendantProjectionChanged(run))
            Changed(ancestor);
    }
    // A session page can already be watching a later queued run.
    /// <inheritdoc />
    public void SessionQueueChanged(string run)
    {
        foreach (string waiting in metadata.SessionQueueChanged(run))
            Changed(waiting);
    }

    /// <inheritdoc />
    public void SharedCallBudgetChanged(string run)
    {
        // execution/metrics exposes root-budget remaining calls even on sibling executions.
        string root = invocationData.FindBudgetRoot(run) ?? run;
        Changed(root);
        Changed(run);
        foreach (string member in invocationData.SharedCallBudgetChanged(root))
            Changed(member);
    }
}
