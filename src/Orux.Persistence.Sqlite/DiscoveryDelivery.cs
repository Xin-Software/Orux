using static Orux.Persistence.Sqlite.DiscoveryCycle;
using Orux.Application;
using System.Globalization;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DiscoveryCycle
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
            if (id == null || !writer.Queries.Get<DiscoveryBudgetAvailableQuery, bool>(
                new DiscoveryBudgetAvailableQuery((int)limit)).Value
                || !accounting.CanDiscover(id))
                return null;
            try
            {
                return PrepareDiscovery(AvailableSession(revision), id);
            }
            catch (ApiError error)
            {
                _ = writer.Commands.Send<FailDiscoveryCommand, int>(
                    new FailDiscoveryCommand(DiscoveryPrefix + id, error.Message)).Value;
                return null;
            }
        }
    }

    // Leave the blocked execution and its session intact for operator investigation.
    private BrainRevision AvailableSession(BrainRevision current)
    {
        if (Sessions.BlockingRun("local", current.SessionId) == null)
            return current;
        return writer.Commands.Send<AvailableSessionCommand, BrainRevision>(
            new AvailableSessionCommand(current)).Value;
    }

    internal static string DiscoveryItem(string activation) =>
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
        _ = writer.Commands.Send<EligibleOpportunityCommand, int>(
            new EligibleOpportunityCommand(id)).Value;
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
        _ = writer.Commands.Send<ReconcileDiscoveryCommand, int>(
            new ReconcileDiscoveryCommand(run, state, detail, wake, reference, verdict)).Value;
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

    internal int CompleteDiscovery(string run, string state, string? detail, long? wake)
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
}

internal sealed record AvailableSessionCommand(BrainRevision Current)
    : ICommand<BrainRevision>;

internal sealed class AvailableSessionHandler(
    SqliteWriteContext writer,
    DiscoveryCycle ledger)
    : CommandHandler<AvailableSessionCommand, BrainRevision>
{
    /// <inheritdoc />
    protected override BrainRevision Execute(AvailableSessionCommand message)
    {
        BrainRevision current = message.Current;
        BrainRevision next =
            ledger.Configuration.PinBrain(current.Workflow, current.Version, "none");
        writer.Discovery.DiscoveryConfig.UpdateAvailableSession(
            JsonSerializer.Serialize(next));
        return next;
    }
}

internal sealed record EligibleOpportunityCommand(string Id)
    : ICommand<int>;

internal sealed class EligibleOpportunityHandler(
    SqliteWriteContext writer)
    : CommandHandler<EligibleOpportunityCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(EligibleOpportunityCommand message)
    {
        string id = message.Id;
        return writer.Discovery.DiscoveryItems.UpdateEligibleOpportunity(id);
    }
}

internal sealed record ReconcileDiscoveryCommand(
    Run Run,
    string State,
    string? Detail,
    long? Wake,
    string? Reference,
    BrainDisposition? Verdict)
    : ICommand<int>;

internal sealed class ReconcileDiscoveryHandler(DiscoveryCycle ledger)
    : CommandHandler<ReconcileDiscoveryCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ReconcileDiscoveryCommand message)
    {
        int changed = ledger.CompleteDiscovery(
            message.Run.RunId,
            message.State,
            message.Detail,
            message.Wake);
        ledger.Experiments.CloseExperiment(message.Reference, message.State, message.Verdict);
        return changed;
    }
}

internal sealed record FailDiscoveryCommand(string EventId, string Reason)
    : ICommand<int>;

internal sealed class FailDiscoveryHandler(SqliteWriteContext writer)
    : CommandHandler<FailDiscoveryCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(FailDiscoveryCommand message)
    {
        return writer.Discovery.DiscoveryItems.UpdateFailDiscovery(
            DiscoveryItem(message.EventId),
            message.Reason);
    }
}
