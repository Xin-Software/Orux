using static Orux.Application.Exploration.DiscoveryEvents;
using System.Text.Json;
using static Orux.Application.Brain.BrainInbox;

namespace Orux.Application.Brain;

internal sealed class BrainAdmission(
    IBrainStore brainData,
    GrantAuthority Access,
    BudgetPolicy Budget,
    ExecutionLimits Limits,
    OperatingAllowance accounting,
    ReviewQueue Reviews,
    IQueryBus queries,
    Catalog catalog,
    DiscoveryAssignments assignments,
    BrainStimulusReader brainStimulusReader)
{
    internal Submission PrepareActivation(BrainConfig config, BrainReceipt next)
    {
        BrainRevision active = config.Active;
        string? grant = EventGrant(next.EventId);
        if (grant != null)
            Access.CheckBrainGrant(grant, next.ConversationId, config, reserve: false);
        JsonElement request = JsonSerializer.SerializeToElement(
            new
            {
                sessionId = active.SessionId,
                workflow = active.Workflow,
                workflowVersion = active.Version,
                idempotencyKey = Guid.NewGuid().ToString("N"),
                input = new { value = brainStimulusReader.Stimulus(next, null, []) },
            });
        return Submission.Parse(request, null, null, queries, catalog, "local") with
        {
            GrantId = grant,
            BrainEvent = next.EventId,
        };
    }

    internal void AttachActivation(Submission input, string run)
    {
        if (input.BrainEvent is string id && IsDiscovery(id))
        {
            assignments.ClaimDiscovery(input, run);
            if (!accounting.AdmitOperating(run))
                throw new ApiError(409, "brain_changed");
            return;
        }
        BrainConfig config = brainData.RequireBrain();
        if (!config.Enabled || config.Active.SessionId != input.SessionId
            || !brainData.TryActivate(run, input.BrainEvent))
            throw new ApiError(409, "brain_changed");
        if (input.GrantId is { } grant)
        {
            string thread = (string)brainData.GetThreadByEvent(input.BrainEvent)!;
            Access.CheckBrainGrant(grant, thread, config, reserve: false);
        }
        // Deferral replaces the inbox run. Accepted work retains its original event.
        brainData.LinkActivation(run, input.BrainEvent);
        if (Limits.Weekly is { Operating: true } && Budget.NeedsInference(input.Version, [])
            && !accounting.AdmitOperating(run))
            throw new ApiError(409, "brain_changed");
    }

    internal void RefreshBrainQueue(BrainConfig config)
    {
        Reviews.QueueReviews();
        Budget.RefreshStimuli(config);
    }
}
