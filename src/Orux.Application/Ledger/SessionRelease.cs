using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

internal sealed class SessionRelease(
    ActiveRunRegistry Active,
    SessionCheckouts sessionCheckouts,
    LedgerSessions ledgerSessions,
    IRunReader runReader)
{
    internal Run ReleaseBlocker(string owner, string session, string run)
    {
        if (ledgerSessions.BlockingRun(owner, session) != run)
            throw new ApiError(409, "session_blocker_changed");
        if (sessionCheckouts.CheckoutTree(run).Any(
            member => member.Busy || !IsTerminal(member.State) || Active.HasOperation(member.Id)))
            throw new ApiError(409, "execution_still_active");
        sessionCheckouts.ReleaseCheckout(run);
        ledgerSessions.RetireContexts(run);
        return runReader.RequireRun(owner, run);
    }
}
