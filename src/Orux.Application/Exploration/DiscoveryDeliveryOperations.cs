using static Orux.Application.Exploration.DiscoveryEvents;
using System.Globalization;
using System.Text.Json;
using static Orux.Application.Runs.RunFacts;

namespace Orux.Application.Exploration;

internal sealed class DiscoveryDelivery(
    IBrainStore brainData,
    ICommandBus commands,
    IDiscoveryStore discoveryData,
    IRunMetadataReader metadata,
    IInvocationReader invocationData,
    IQueryBus queries,
    ILedgerSynchronization synchronization,
    ExperimentReviews Experiments,
    Catalog catalog,
    OperatingAllowance accounting,
    IRunReader runReader,
    DiscoveryQueue discoveryQueue,
    SessionManagement sessionManagement)
{
    internal Submission? NextDiscovery()
    {
        lock (synchronization.Sync)
        {
            if (discoveryQueue.DiscoveryRevision() is not { } revision)
                return null;
            if (discoveryData.NextDiscoveryItem() is string run)
            {
                ReconcileDiscovery(runReader.RequireRun("local", run));
                return null;
            }
            if (discoveryData.AvailableHourlyLimit()
                is not long limit || brainData.Config() is not { Enabled: true })
                return null;
            if (Interval > 0 && discoveryData.WindowDue(DiscoveryTime - Interval))
                _ = commands.Send<FlushWindowCommand, bool>(new()).Require();
            string? id = EligibleOpportunity(revision);
            if (id == null || !queries.Get<DiscoveryBudgetAvailableQuery, bool>(
                new DiscoveryBudgetAvailableQuery((int)limit)).Require()
                || !accounting.CanDiscover(id))
                return null;
            try
            {
                return PrepareDiscovery(AvailableSession(revision), id);
            }
            catch (ApiError error)
            {
                _ = commands.Send<FailDiscoveryCommand, int>(
                    new FailDiscoveryCommand(DiscoveryPrefix + id, error.Message)).Require();
                return null;
            }
        }
    }

    // Leave the blocked execution and its session intact for operator investigation.
    private BrainRevision AvailableSession(BrainRevision current)
    {
        if (sessionManagement.BlockingRun("local", current.SessionId) == null)
            return current;
        return commands.Send<AvailableSessionCommand, BrainRevision>(
            new AvailableSessionCommand(current)).Require();
    }

    private string? EligibleOpportunity(BrainRevision revision)
    {
        string? id = discoveryData.ReadEligibleOpportunityId(
                         accounting.OpenForNewWork(),
                         Experiments.CanReviewExperiments(revision));
        if (id == null)
            return null;
        if (!discoveryData.IsExpired(id))
            return id;
        _ = commands.Send<EligibleOpportunityCommand, int>(
            new EligibleOpportunityCommand(id)).Require();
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
        long step = (long)discoveryData.GetStepById(id)!;
        return Submission.Parse(request, null, null, queries, catalog, "local") with
        {
            BrainEvent = DiscoveryPrefix + id + (step == 0 ? "" : "/" + step),
        };
    }

    private void ReconcileDiscovery(Run run)
    {
        if (!IsTerminal(run.State))
            return;
        string state = "failed";
        string? detail = run.Reason ?? run.State;
        long? wake = null;
        string? reference =
            discoveryData.ReadReconcileDiscovery(run.RunId);
        BrainDisposition? verdict = null;
        if (run.State == "completed" && run.Result is { ValueKind: JsonValueKind.String } text)
        {
            try
            {
                // Recovery may inspect a valid disposition after its wake time.
                string completed = (string)metadata.GetUpdatedById(run.RunId)!;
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
        _ = commands.Send<ReconcileDiscoveryCommand, int>(
            new ReconcileDiscoveryCommand(run, state, detail, wake, reference, verdict)).Require();
    }

    private string? CapacityWait(string root) =>
        invocationData.ReadCapacityWait(root);
}
