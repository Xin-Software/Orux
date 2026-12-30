using Orux.Core;
using System.Text.Json;
using static Orux.Application.Brain.BrainPolicy;

namespace Orux.Application.Exploration;

/// <summary>Checks workflow safety before applying discovery settings.</summary>
public sealed class DiscoveryConfiguration
{
    private readonly IBrainStore brainData;
    private readonly IDiscoveryStore discoveryData;
    private readonly BrainConfiguration Configuration;
    private readonly Catalog Catalog;
    private readonly DiscoveryQueue discoveryQueue;

    internal DiscoveryConfiguration(
        IBrainStore brainData,
        IDiscoveryStore discoveryData,
        BrainConfiguration Configuration,
        Catalog Catalog,
        DiscoveryQueue discoveryQueue)
    {
        this.brainData = brainData;
        this.discoveryData = discoveryData;
        this.Configuration = Configuration;
        this.Catalog = Catalog;
        this.discoveryQueue = discoveryQueue;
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
        brainData.RequireBrain();
        if (Catalog.DesignFor(version) is not { } graph || graph.Id != workflow
            || !DiscoveryAllowed(graph, []))
            throw new ApiError(422, "unsafe_discovery_workflow");
        BrainRevision revision = discoveryQueue.DiscoveryRevision() is { } prior
            && prior.Version == version
            ? prior : Configuration.PinBrain(workflow, version, "none");
        var policy = new DiscoveryPolicy(hourly, intake, paused);
        return discoveryData.Save(revision, policy.Resolve(
            hourly == -1 ? discoveryData.LoadPolicy()?.Hourly : null));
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
}
