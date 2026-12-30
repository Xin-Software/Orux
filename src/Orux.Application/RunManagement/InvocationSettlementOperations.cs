using Orux.Core;

namespace Orux.Application.RunManagement;

internal sealed class InvocationSettlement(
    IContextReader contextData,
    IExecutionStore executionData,
    ISessionStateStore checkouts,
    IQueryBus queries,
    SessionContexts sessionContexts,
    SessionsReader sessionsReader)
{
    private string[] SettleChildSessions(List<Invocation> receipts)
    {
        var nested = new List<string>();
        foreach (Invocation receipt in receipts)
        {
            if (
                executionData.GetSessionById(receipt.Child)
                is string session
            )
            {
                if (receipt.State == "completed")
                    sessionContexts.PublishContext(receipt.Child);
                if (
                    receipt.State is not ("uncertain" or "interrupted")
                    && !queries.Get<AmbiguousQuery, bool>(
                        new(receipt.Child)).Require()
                )
                {
                    checkouts.ReleaseChild(receipt.Root, session);
                }
            }
            else if (receipt.State == "completed")
                nested.Add(receipt.Child);
        }
        return nested.ToArray();
    }

    internal List<Invocation> ReconcileCalls(
        string parent,
        string visit,
        List<Invocation> receipts)
    {
        string[] successful = SettleChildSessions(receipts);
        if (
            successful.Length != 0
            && contextData.HasId(parent)
            && sessionContexts.MergeContexts(successful, sessionsReader.ContextId(parent))
                is { } conflict
        )
            return receipts
                .Select(
                    r =>
                    successful.Contains(r.Child)
                        ? r with
                        {
                            State = "failed",
                            Output = null,
                            Outcome = null,
                            Operational = new OperationalFailure(
                                "session_conflict",
                                conflict,
                                new(parent, visit)),
                        }
                        : r)
                .ToList();
        return receipts;
    }
}
