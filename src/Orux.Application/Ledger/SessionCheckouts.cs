namespace Orux.Application.Ledger;

internal sealed class SessionCheckouts(
    ICommitActions commits,
    IExecutionChanges executionChanges,
    IExecutionStore executionData,
    LedgerSessions Sessions,
    ISessionStateStore checkouts,
    InvocationHistory invocationHistory,
    RunStatus runStatus,
    RunSignals runSignals)
{
    // Part of Next's write transaction. No partial checkout survives a conflict.
    internal void Acquire(string run, bool dispatch = true)
    {
        string root = invocationHistory.TraceParent(run).Root;
        if (dispatch)
            executionData.ClearQuiet(run);
        if (checkouts.AcquireCheckout(root))
        {
            Sessions.AcquireContext(root);
            foreach (string child in Sessions.OutstandingDelegates(root))
                Sessions.AcquireContext(child);
        }
    }

    private bool HoldsCheckout((string Id, string State, bool Quiet, bool Busy) member)
    {
        return Checkout.RequiresOwnership(member.State, member.Quiet, member.Busy)
            || runStatus.Ambiguous(member.Id);
    }

    internal List<(string Id, string State, bool Quiet, bool Busy)> CheckoutTree(string root) =>
        executionData.CheckoutTree(root).Select(r =>
            (
                Id: r.Id,
                State: r.State,
                Quiet: r.Quiet,
                Busy: r.Busy)).ToList();

    internal void ReleaseIfIdle(string root)
    {
        if (!checkouts.HasHolder(root))
            return;
        List<(string Id, string State, bool Quiet, bool Busy)> tree = CheckoutTree(root);
        if (tree.Any(HoldsCheckout))
            return;
        if (tree.Single(m => m.Id == root).State is "completed" or "suspended")
            Sessions.PublishContext(root);
        foreach (string child in Sessions.OutstandingDelegates(root))
            if (tree.Single(m => m.Id == child).State == "suspended")
                Sessions.PublishContext(child);
        ReleaseCheckout(root);
        if (tree.Single(m => m.Id == root).State is "completed" or "failed" or "cancelled")
            Sessions.RetireContexts(root);
    }

    internal void ReleaseCheckout(string root)
    {
        checkouts.ReleaseCheckout(root);
        executionChanges.Changed(root);
        commits.AfterCommit(runSignals.Wake);
    }
}
