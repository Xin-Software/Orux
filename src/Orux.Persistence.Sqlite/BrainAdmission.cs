using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainConfiguration;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.DiscoveryCommands;

namespace Orux.Persistence.Sqlite;

internal sealed class BrainAdmission(
    SqliteWriteContext writer,
    GrantCommands Access,
    BudgetQueries Budget,
    DiscoveryCommands Discovery,
    ExecutionLimits Limits,
    SqliteAccounting accounting,
    LearningCommands Learning,
    BrainStimulus Stimuli,
    RunCommands Runs)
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
                input = new { value = Stimuli.Stimulus(next, null, []) },
            });
        return Submission.Parse(request, null, null, Runs, "local") with
        {
            GrantId = grant,
            BrainEvent = next.EventId,
        };
    }

    internal void AttachActivation(Submission input, string run)
    {
        if (input.BrainEvent is string id && IsDiscovery(id))
        {
            Discovery.ClaimDiscovery(input, run);
            if (!accounting.AdmitOperating(run))
                throw new ApiError(409, "brain_changed");
            return;
        }
        BrainConfig config = writer.Brain.RequireBrain();
        if (!config.Enabled || config.Active.SessionId != input.SessionId
            || writer.Brain.BrainInbox.UpdateAttachActivation(run, input.BrainEvent) != 1)
            throw new ApiError(409, "brain_changed");
        if (input.GrantId is { } grant)
        {
            string thread = (string)writer.Brain.BrainInbox.GetThreadByEvent(input.BrainEvent)!;
            Access.CheckBrainGrant(grant, thread, config, reserve: false);
        }
        // Deferral replaces the inbox run. Accepted work retains its original event.
        writer.Brain.BrainOrigins.InsertAttachActivation(run, input.BrainEvent);
        if (Limits.Weekly is { Operating: true } && Budget.NeedsInference(input.Version, [])
            && !accounting.AdmitOperating(run))
            throw new ApiError(409, "brain_changed");
    }

    internal void RefreshBrainQueue(BrainConfig config)
    {
        Learning.QueueReviews();
        Budget.RefreshStimuli(config);
    }
}
