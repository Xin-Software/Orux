using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.BrainPolicy;

namespace Orux.Application.Ledger;

public sealed partial class DiscoveryCycle
{
    internal BrainRevision? DiscoveryRevision() =>
        writer.Discovery.ReadDiscoveryRevision();

    /// <summary>Installs the discovery configuration.</summary>
    public object InstallDiscovery(
        string workflow,
        string version,
        long hourly,
        string? intake = null)
    {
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
        if (DiscoveryPolicy.Error(hourly, intake) is { } error)
            throw new ApiError(422, error);
        writer.Brain.RequireBrain();
        if (Catalog.DesignFor(version) is not { } graph || graph.Id != workflow
            || !DiscoveryAllowed(graph, []))
            throw new ApiError(422, "unsafe_discovery_workflow");
        BrainRevision revision = DiscoveryRevision() is { } prior
            && prior.Version == version
            ? prior : Configuration.PinBrain(workflow, version, "none");
        var policy = new DiscoveryPolicy(hourly, intake, paused);
        return writer.Discovery.Save(revision, policy.Resolve(
            hourly == -1 ? writer.Discovery.ReadSaveDiscovery() : null));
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

    /// <summary>Returns the discovery method.</summary>
    public static bool DiscoveryMethod(string method) => DiscoveryMethods.Contains(method);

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
        if (writer.Discovery.ReadReleaseDiscovery(id) is not string run)
            return;
        if (Runs.Get("local", run).SessionId is string session
            && Sessions.BlockingRun("local", session) == run)
            Sessions.ReleaseBlocker("local", session, run);
    }

    internal int ConfigureDiscovery(string action, long hourly) => action switch
    {
        "agent" or "automatic" => writer.Discovery.UpdateConfigureDiscoveryIntake(
                                action),
        "pause" or "resume" => writer.Discovery.UpdateConfigureDiscoveryPaused(
                                action == "pause" ? 1 : 0),
        "unthrottle" => writer.Discovery.UpdateConfigureDiscoveryHourly(),
        "budget" when hourly is >= 0 and <= 1000 =>
            writer.Discovery.UpdateConfigureDiscovery(hourly),
        _ => throw new ApiError(422, "invalid_discovery_action"),
    };

    /// <summary>Changes discovery scheduling.</summary>
    public object ControlDiscovery(string action, string? id, long hourly)
    {
        _ = writer.Commands.Send<ControlDiscoveryCommand, int>(
            new ControlDiscoveryCommand(action, id, hourly)).Value;
        return writer.Queries.Get<DiscoveryStatusQuery, object>(
            new DiscoveryStatusQuery(Offset: 0)).Value;
    }
}
