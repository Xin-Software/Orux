using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.DiscoveryCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class BrainOperations
{
    // Only Discovery receives routine updates. Foreground work can request Progress.
    string? IBrainGuidance.EffortFor(string run)
    {
        lock (writer.Sync)
        {
            if (writer.Brain.BrainInbox.ReadEffortFor(run) is not string id || !IsDiscovery(id))
                return null;
            Usage usage = accounting.UsageForRun(run, true);
            if (usage.Calls == 0)
                return null;
            return $"Activation effort so far: requests={usage.Calls}, "
                + $"{usage.ReportedInput} input tokens, {usage.ReportedOutput} output tokens, "
                + $"{usage.Unsettled} unsettled requests.";
        }
    }

    // The authenticated activation fixes the scope. Never accept another run from the model.
    internal object ObjectiveProgress(BrainReceipt item)
    {
        lock (writer.Sync)
        {
            string run = item.RunId!;
            bool discovery = IsDiscovery(item.EventId);
            return new
            {
                item.EventId,
                runId = run,
                layer = discovery ? "discovery" : "foreground",
                objective = CurrentObjective(item, discovery),
                elapsedSeconds = writer.Execution.Runs.ReadObjectiveProgress(run),
                environment =
                    writer.Session.Sessions.ReadObjectiveProgress(run) ?? "none",
                context =
                    writer.Execution.ActivityOccurrences.ObjectiveProgress(run)
                        .Select(r => JsonSerializer.Deserialize<JsonElement?>(r)).SingleOrDefault(),
                usage = accounting.UsageForRun(run, true),
                cumulative = CumulativeProgress(item, discovery),
                procedureEffort = Effort.ProcedureEffort(item),
                recentInvestigations = discovery ? Discovery.InvestigationCosts() : null,
                limits = Effort.ExecutionPressure(run),
                commands = RecentCommands(run),
                children = writer.Execution.Invocations.ObjectiveProgress(run).Select(r => new
                {
                    runId = r.Id,
                    workflow = r.Workflow,
                    state = r.State,
                }).ToList(),
            };
        }
    }

    // The two indexes bind continuations to an event or item, independent of session reuse.
    private object CumulativeProgress(BrainReceipt item, bool discovery) =>
        writer.Usage.Attempts.CumulativeProgress(
                                discovery,
                                discovery ? item.Text : item.EventId).Select(r => new
                                {
                                    activations = r.Activations,
                                    requests = r.Requests,
                                    inputTokens = r.InputTokens,
                                    outputTokens = r.OutputTokens,
                                    unsettled = r.Unsettled,
                                    commands = r.Commands,
                                    nonzeroExits = r.NonzeroExits,
                                }).Single();

    private object RecentCommands(string run) =>
        writer.Dispatch.LocalCalls.RecentCommands(run).Select(r => new
        {
            callId = r.Id,
            status = r.Status,
            exitCode = r.ExitCode is null ? (int?)null : r.ExitCode.Value,
            started = r.Started,
            settled = r.Settled,
        }).ToList();

    private object? CurrentObjective(BrainReceipt item, bool discovery) =>
        discovery
            ? writer.Discovery.DiscoveryItems.ReadCurrentObjective(item.RunId)
            : writer.Conversation.FocusPins.GetObjectiveByEvent(item.EventId);

    internal object ResourcePressure()
    {
        lock (writer.Sync)
            return new
            {
                scope = "installation",
                commitments = writer.Promise.BrainPromises.ReadResourcePressureCount(),
                nextReview = writer.Promise.BrainPromises.ReadResourcePressure(),
                inbox = writer.Brain.BrainInbox.ReadResourcePressureCount(),
                waitingOperators = writer.Brain.BrainInbox.ReadResourcePressure(),
                discovery = writer.Discovery.DiscoveryItems.ReadResourcePressure(),
                storage = new
                {
                    source = "SQLite",
                    allocatedPages = writer.Scalar("PRAGMA page_count"),
                    reusablePages = writer.Scalar("PRAGMA freelist_count"),
                    pageBytes = writer.Scalar("PRAGMA page_size"),
                    maximumPages = writer.Scalar("PRAGMA max_page_count"),
                },
            };
    }
}
