using Orux.Core;

namespace Orux.Application.Sessions;

internal sealed class SessionCheckouts(
    ICommitActions commits,
    IExecutionChanges executionChanges,
    IExecutionStore executionData,
    ISessionStateStore checkouts,
    IQueryBus queries,
    RunSignals runSignals,
    SessionContexts sessionContexts,
    SessionManagement sessionManagement)
{
    // Part of Next's write transaction. No partial checkout survives a conflict.
    internal void Acquire(string run, bool dispatch = true)
    {
        string root = queries.Get<TraceParentQuery, InvocationOrigin>(
            new(run)).Require().Root;
        if (dispatch)
            executionData.ClearQuiet(run);
        if (checkouts.AcquireCheckout(root))
        {
            sessionContexts.AcquireContext(root);
            foreach (string child in sessionManagement.OutstandingDelegates(root))
                sessionContexts.AcquireContext(child);
        }
    }

    private bool HoldsCheckout((string Id, string State, bool Quiet, bool Busy) member)
    {
        return Checkout.RequiresOwnership(member.State, member.Quiet, member.Busy)
            || queries.Get<AmbiguousQuery, bool>(
                new(member.Id)).Require();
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
            sessionContexts.PublishContext(root);
        foreach (string child in sessionManagement.OutstandingDelegates(root))
            if (tree.Single(m => m.Id == child).State == "suspended")
                sessionContexts.PublishContext(child);
        ReleaseCheckout(root);
        if (tree.Single(m => m.Id == root).State is "completed" or "failed" or "cancelled")
            sessionContexts.RetireContexts(root);
    }

    internal void ReleaseCheckout(string root)
    {
        checkouts.ReleaseCheckout(root);
        executionChanges.Changed(root);
        commits.AfterCommit(runSignals.Wake);
    }
}
