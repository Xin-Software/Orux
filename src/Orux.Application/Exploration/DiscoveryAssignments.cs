using static Orux.Application.Exploration.DiscoveryEvents;
using Orux.Core;
using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.Exploration;

internal sealed class DiscoveryAssignments(
    IBrainStore brainData,
    IDiscoveryStore discoveryData,
    IRunReader runReader,
    OperatingAllowance Attention,
    BudgetPolicy Budget,
    SessionRelease sessionRelease,
    DiscoveryQueue discoveryQueue,
    SessionManagement sessionManagement)
{
    // Admission commits the claim and its protected execution together.
    internal void ClaimDiscovery(Submission input, string run)
    {
        string id = DiscoveryItem(input.BrainEvent!);
        if (!brainData.RequireBrain().Enabled
            || discoveryQueue.DiscoveryRevision()?.SessionId != input.SessionId
            || !discoveryData.TryClaim(run, id))
            throw new ApiError(409, "brain_changed");
        brainData.AttachDiscovery(run, id, input.BrainEvent, Now());
    }

    internal void ReleaseDiscovery(string id)
    {
        if (discoveryData.ReadReleaseDiscovery(id) is not string run)
            return;
        if (runReader.RequireRun("local", run).SessionId is string session
            && sessionManagement.BlockingRun("local", session) == run)
            sessionRelease.ReleaseBlocker("local", session, run);
    }

    internal int CompleteDiscovery(string run, string state, string? detail, long? wake)
    {
        if (state == "deferred")
            Attention.CheckOperatingLease(run);
        // Only a successful disposition releases a staged interest. Earlier releases stand.
        brainData.CompleteDiscovery(run, state);
        if (discoveryData.ForRun(run) is not { } item)
            return 0;
        long now = DiscoveryTime;
        DiscoveryWork next = item.Complete(
            state,
            detail,
            wake,
            detail == "weekly_budget_exhausted" ? Budget.WeeklyReset() : now,
            now);
        if (!discoveryData.Save(item, next))
            throw new ApiError(409, "discovery_conflict");
        return 1;
    }
}
