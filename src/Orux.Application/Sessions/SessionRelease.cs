using Orux.Core;
using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.Sessions;

internal sealed class SessionRelease(
    ActiveRunRegistry Active,
    SessionCheckouts sessionCheckouts,
    IRunReader runReader,
    SessionContexts sessionContexts,
    SessionManagement sessionManagement)
{
    internal Run ReleaseBlocker(string owner, string session, string run)
    {
        if (sessionManagement.BlockingRun(owner, session) != run)
            throw new ApiError(409, "session_blocker_changed");
        if (sessionCheckouts.CheckoutTree(run).Any(
            member => member.Busy || !IsTerminal(member.State) || Active.HasOperation(member.Id)))
            throw new ApiError(409, "execution_still_active");
        sessionCheckouts.ReleaseCheckout(run);
        sessionContexts.RetireContexts(run);
        return runReader.RequireRun(owner, run);
    }
}
