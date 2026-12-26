using System.Globalization;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DiscoveryCommands
{
    // A claim and its protected execution are committed by the same admission transaction.
    internal Submission? NextDiscovery()
    {
        lock (writer.Sync)
        {
            if (DiscoveryRevision() is not { } revision)
                return null;
            if (writer.Discovery.DiscoveryItems.ReadNextDiscovery() is string run)
            {
                ReconcileDiscovery(Runs.Get("local", run));
                return null;
            }
            if (writer.Discovery.DiscoveryConfig.ReadNextDiscovery()
                is not long limit || writer.Brain.Config() is not { Enabled: true })
                return null;
            string? id = EligibleOpportunity(revision);
            if (id == null || !Resources.DiscoveryBudgetAvailable((int)limit)
                || !accounting.CanDiscover(id))
                return null;
            try
            {
                return PrepareDiscovery(AvailableSession(revision), id);
            }
            catch (ApiError error)
            {
                FailDiscovery(DiscoveryPrefix + id, error.Message);
                return null;
            }
        }
    }

    // Leave the blocked execution and its session intact for operator investigation.
    private BrainRevision AvailableSession(BrainRevision current)
    {
        if (Sessions.BlockingRun("local", current.SessionId) == null)
            return current;
        return writer.Write(
            () =>
            {
                BrainRevision next =
                    Configuration.PinBrain(current.Workflow, current.Version, "none");
                writer.Discovery.DiscoveryConfig.UpdateAvailableSession(
                    JsonSerializer.Serialize(next));
                return next;
            });
    }

    private static string DiscoveryItem(string activation) =>
        activation[DiscoveryPrefix.Length..].Split('/')[0];

    private string? EligibleOpportunity(BrainRevision revision)
    {
        string? id = writer.Discovery.DiscoveryItems.ReadEligibleOpportunityId(
                         accounting.OpenForNewWork(),
                         Experiments.CanReviewExperiments(revision)) as string;
        if (id == null)
            return null;
        if (writer.Discovery.DiscoveryItems.ReadEligibleOpportunity(id) == null)
            return id;
        writer.Write(
            () => writer.Discovery.DiscoveryItems.UpdateEligibleOpportunity(id));
        return null;
    }

    private Submission PrepareDiscovery(BrainRevision revision, string id)
    {
        JsonElement request = JsonSerializer.SerializeToElement(
            new
            {
                sessionId = revision.SessionId,
                workflow = revision.Workflow,
                workflowVersion = revision.Version,
                idempotencyKey = Guid.NewGuid().ToString("N"),
                input = new { value = id },
            });
        long step = (long)writer.Discovery.DiscoveryItems.GetStepById(id)!;
        return Submission.Parse(request, null, null, Runs, "local") with
        {
            BrainEvent = DiscoveryPrefix + id + (step == 0 ? "" : "/" + step),
        };
    }

    internal void ClaimDiscovery(Submission input, string run)
    {
        string id = DiscoveryItem(input.BrainEvent!);
        if (!writer.Brain.RequireBrain().Enabled
            || DiscoveryRevision()?.SessionId != input.SessionId
            || writer.Discovery.DiscoveryItems.UpdateClaimDiscovery(run, id) != 1)
            throw new ApiError(409, "brain_changed");
        writer.Brain.BrainInbox.UpdateClaimDiscovery(run, id, input.BrainEvent, Now());
    }

    private void ReconcileDiscovery(Run run)
    {
        if (!IsTerminal(run.State))
            return;
        string state = "failed";
        string? detail = run.Reason ?? run.State;
        long? wake = null;
        string? reference =
            writer.Discovery.DiscoveryItems.ReadReconcileDiscovery(run.RunId) as string;
        BrainDisposition? verdict = null;
        if (run.State == "completed" && run.Result is { ValueKind: JsonValueKind.String } text)
        {
            try
            {
                // Recovery may inspect a valid disposition after its wake time.
                string completed = (string)writer.Execution.Runs.GetUpdatedById(run.RunId)!;
                string output = text.GetString()!;
                BrainDisposition decision = BrainDisposition.Read(
                    output,
                    DateTimeOffset.Parse(completed, CultureInfo.InvariantCulture));
                if (reference != null)
                    verdict = Experiments.CheckVerdict(decision, reference, output);
                state = decision.State switch
                {
                    "handled" or "ignored" => "done",
                    "deferred" => "deferred",
                    _ => "failed",
                };
                detail = decision.Reason;
                wake = DiscoveryWake(decision.Wake);
            }
            catch (ApiError error)
            {
                detail = error.Message;
            }
        }
        if (run.State == "failed" && CapacityWait(run.RunId) is string reason)
        {
            state = "capacity";
            detail = reason;
        }
        if (run.State is "uncertain" or "interrupted")
            state = "uncertain";
        writer.Write(
            () =>
            {
                int changed = CompleteDiscovery(run.RunId, state, detail, wake);
                Experiments.CloseExperiment(reference, state, verdict);
                return changed;
            });
    }

    // Queue times use whole seconds. Never run a deferred continuation before its deadline.
    private static long? DiscoveryWake(string? deadline)
    {
        if (deadline == null)
            return null;
        DateTimeOffset at = DateTimeOffset.Parse(deadline, CultureInfo.InvariantCulture);
        long seconds = at.ToUnixTimeSeconds();
        return at.Ticks % TimeSpan.TicksPerSecond == 0 ? seconds : seconds + 1;
    }

    private string? CapacityWait(string root) =>
        writer.Execution.Invocations.ReadCapacityWait(root) as string;

    private int CompleteDiscovery(string run, string state, string? detail, long? wake)
    {
        if (state == "deferred")
            Attention.CheckOperatingLease(run);
        // Only a successful disposition releases a staged interest. Earlier releases stand.
        writer.Brain.BrainInbox.UpdateCompleteDiscovery(run, state);
        return writer.Discovery.DiscoveryItems.UpdateCompleteDiscovery(
                   run,
                   state,
                   detail,
                   wake,
                   detail == "weekly_budget_exhausted" ? Budget.WeeklyReset() : DiscoveryTime);
    }

    internal void FailDiscovery(string eventId, string reason) => writer.Write(
        () => writer.Discovery.DiscoveryItems.UpdateFailDiscovery(DiscoveryItem(eventId), reason));
}
