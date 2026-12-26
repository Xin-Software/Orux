using Orux.Application;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainPolicy;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DiscoveryCycle
{
    internal BrainRevision? DiscoveryRevision() =>
        writer.Discovery.DiscoveryConfig.ReadDiscoveryRevision() is string json
            ? JsonSerializer.Deserialize<BrainRevision>(json) : null;

    internal object InstallDiscovery(
        string workflow,
        string version,
        long hourly,
        string? intake = null)
    {
        if (intake is not (null or "agent" or "automatic"))
            throw new ApiError(422, "invalid_intake");
        if (hourly is < -1 or > 1000)
            throw new ApiError(422, "invalid_discovery_budget");
        _ = writer.Commands.Send<InstallDiscoveryCommand, int>(
            new InstallDiscoveryCommand(workflow, version, hourly, intake)).Value;
        Runs.discoveryReady.TrySetResult();
        return writer.Queries.Get<DiscoveryStatusQuery, object>(
            new DiscoveryStatusQuery(Offset: 0)).Value;
    }

    internal int SaveDiscovery(
        string workflow,
        string version,
        long hourly,
        string? intake,
        bool paused)
    {
        writer.Brain.RequireBrain();
        if (Catalog.DesignFor(version) is not { } graph || graph.Id != workflow
            || !DiscoveryAllowed(graph, []))
            throw new ApiError(422, "unsafe_discovery_workflow");
        BrainRevision revision = DiscoveryRevision() is { } prior
            && prior.Version == version
            ? prior : Configuration.PinBrain(workflow, version, "none");
        return writer.Discovery.DiscoveryConfig.InsertSaveDiscovery(
                   JsonSerializer.Serialize(revision),
                   hourly == -1 ? writer.Discovery.DiscoveryConfig.ReadSaveDiscovery() ?? 24
                : hourly,
                   intake,
                   paused ? 1 : 0);
    }

    private static readonly HashSet<string> DiscoveryMethods =
    [
        "settle", "investigate", "retrieveGraph", "remember",
        "encode", "define", "compare",
        "discoveryGraph", "relate", "reviewLink",
        "history", "budget", "progress", "interest", "signal", "explore", "research",
    ];

    private static readonly HashSet<string> DiscoveryActivities =
    [
        "Route experiment", "Validate settlement",
        "Custom Inference",
        "Create Context", "Custom Agent", "Append Context", "Select Context",
        "Workflow Input", "Managed Agent", "Managed Inference", "Call workflow", "Return",
        "Branch", "Transform",
    ];

    internal static bool DiscoveryMethod(string method) => DiscoveryMethods.Contains(method);

    private bool DiscoveryAllowed(WorkflowDesign graph, HashSet<string> seen) =>
        graph.Rows.All(
            row => DiscoveryActivity(row) && Bindings(row).All(key => DiscoveryCall(key, seen)));

    private bool DiscoveryCall(string key, HashSet<string> seen)
    {
        if (!Catalog.TryCallable(key, out CallableWorkflow? target))
            return false;
        return !seen.Add(target.Version) || Catalog.DesignFor(target.Version) is { } child
            && DiscoveryAllowed(child, seen);
    }

    private static bool DiscoveryActivity(WorkflowRow row)
    {
        if (row.BrainShell || row.ChildSessions?.Count > 0 || row.FileSource != null)
            return false;
        if (row.Kind == "Agent records")
            return row.Configuration?.TryGetValue("method", out JsonElement method) == true
                && method.GetString() is string name && DiscoveryMethod(name);
        return DiscoveryActivities.Contains(row.Kind);
    }

    internal void ReleaseDiscovery(string id)
    {
        if (writer.Discovery.DiscoveryItems.ReadReleaseDiscovery(id) is not string run)
            return;
        if (Runs.Get("local", run).SessionId is string session
            && Sessions.BlockingRun("local", session) == run)
            Sessions.ReleaseBlocker("local", session, run);
    }

    internal int ConfigureDiscovery(string action, long hourly) => action switch
    {
        "agent" or "automatic" => writer.Discovery.DiscoveryConfig.UpdateConfigureDiscoveryIntake(
                                action),
        "pause" or "resume" => writer.Discovery.DiscoveryConfig.UpdateConfigureDiscoveryPaused(
                                action == "pause" ? 1 : 0),
        "unthrottle" => writer.Discovery.DiscoveryConfig.UpdateConfigureDiscoveryHourly(),
        "budget" when hourly is >= 0 and <= 1000 =>
            writer.Discovery.DiscoveryConfig.UpdateConfigureDiscovery(hourly),
        _ => throw new ApiError(422, "invalid_discovery_action"),
    };

    internal object ControlDiscovery(string action, string? id, long hourly)
    {
        _ = writer.Commands.Send<ControlDiscoveryCommand, int>(
            new ControlDiscoveryCommand(action, id, hourly)).Value;
        return writer.Queries.Get<DiscoveryStatusQuery, object>(
            new DiscoveryStatusQuery(Offset: 0)).Value;
    }
}

internal sealed record DiscoveryStatusQuery(long Offset)
    : IQuery<object>;

internal sealed class DiscoveryStatusHandler(
    SqliteWriteContext writer,
    BudgetPolicy Budget,
    DiscoveryCycle ledger)
    : QueryHandler<DiscoveryStatusQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(DiscoveryStatusQuery message)
    {
        long offset = message.Offset;
        lock (writer.Sync)
        {
            if (ledger.DiscoveryRevision() is not { } active)
                return new { configured = false };
            int hourly = Convert.ToInt32(writer.Discovery.DiscoveryConfig.ReadSaveDiscovery());
            return new
            {
                configured = true,
                intake = writer.Discovery.DiscoveryConfig.ReadAgentIntake(),
                active.Workflow,
                active.Version,
                paused = writer.Discovery.DiscoveryConfig.ReadDiscoveryStatusPaused() is 1L,
                hourly = hourly < 0 ? (int?)null : hourly,
                budgetAvailable =
                    writer.Queries.Get<DiscoveryBudgetAvailableQuery, bool>(
                        new DiscoveryBudgetAvailableQuery(
                            hourly)).Value && Budget.WeeklyAvailable(),
                overflow = writer.Discovery.DiscoveryConfig.ReadDiscoveryStatus(),
                items =
                    writer.Discovery.DiscoveryItems.DiscoveryStatus(Math.Max(0, offset))
                        .Select(r => new
                        {
                            id = r.Id,
                            origin = r.Origin,
                            reason = r.Reason,
                            subject = r.Subject,
                            reference = r.Reference,
                            revision = r.Revision,
                            parent = r.Parent,
                            state = r.State,
                            attempts = r.Attempts,
                            runId = r.Run,
                            detail = r.Detail,
                            created = r.Created,
                            due = r.Due,
                            continuation = r.Step,
                            failures = r.Failures,
                            priority = r.Priority,
                            opportunity = r.Opportunity,
                            decision = r.Decision,
                        }).ToList(),
            };
        }
    }
}

internal sealed record InstallDiscoveryCommand(
    string Workflow,
    string Version,
    long Hourly,
    string? Intake)
    : ICommand<int>;

internal sealed class InstallDiscoveryHandler(DiscoveryCycle ledger)
    : CommandHandler<InstallDiscoveryCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(InstallDiscoveryCommand message)
    {
        return ledger.SaveDiscovery(
            message.Workflow,
            message.Version,
            message.Hourly,
            message.Intake,
            paused: true);
    }
}

internal sealed record ControlDiscoveryCommand(
    string Action,
    string? Id,
    long Hourly)
    : ICommand<int>;

internal sealed class ControlDiscoveryHandler(
    SqliteWriteContext writer,
    SqliteRunLifecycle Runs,
    DiscoveryCycle ledger)
    : CommandHandler<ControlDiscoveryCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ControlDiscoveryCommand message)
    {
        string action = message.Action;
        string? id = message.Id;
        if (ledger.DiscoveryRevision() == null)
            throw new ApiError(409, "discovery_not_installed");
        if (action == "discard" && id != null)
            ledger.ReleaseDiscovery(id);
        int changed = action switch
        {
            "discard" => writer.Discovery.DiscoveryItems.UpdateControlDiscoveryState(id),
            "retry" => writer.Discovery.DiscoveryItems.UpdateControlDiscovery(id),
            _ => ledger.ConfigureDiscovery(action, message.Hourly),
        };
        if (changed == 0)
            throw new ApiError(409, "discovery_conflict");
        writer.AfterCommit(Runs.Wake);
        return changed;
    }
}
