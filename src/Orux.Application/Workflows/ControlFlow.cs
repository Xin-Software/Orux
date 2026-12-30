using System.Runtime.CompilerServices;

namespace Orux.Application.Workflows;

// Published graphs are immutable. Cache the analysis for the lifetime of each revision.
/// <summary>Provides control flow operations.</summary>
public sealed class ControlFlow
{
    /// <summary>Gets the context paths.</summary>
    public Dictionary<string, string> ContextPaths { get; } = [];
    /// <summary>Gets the forks.</summary>
    public Dictionary<string, string[]> Forks { get; } = [];
    /// <summary>Gets the convergences.</summary>
    public Dictionary<string, string> Convergences { get; } = [];
    /// <summary>Identifies exit.</summary>
    public const string Exit = "$finish";
    private static readonly ConditionalWeakTable<WorkflowDesign, ControlFlow> Plans = new();
    /// <summary>Returns the matching definition.</summary>
    public static ControlFlow For(WorkflowDesign graph) =>
        Plans.GetValue(graph, static design => new(design));

    /// <summary>Gets the requires settlement.</summary>
    public HashSet<string> RequiresSettlement { get; } = [];
    /// <summary>Gets the derived.</summary>
    public Dictionary<string, WorkflowRoute> Derived { get; } = [];
    /// <summary>Gets the forward.</summary>
    public Dictionary<string, string[]> Forward { get; }
    /// <summary>Gets the predecessors.</summary>
    public Dictionary<string, string[]> Predecessors { get; }
    internal List<string> Order { get; } = [];
    internal Dictionary<string, HashSet<string>> Guaranteed { get; } = [];

    /// <summary>Lists the matching workflow routes.</summary>
    public IEnumerable<WorkflowRoute> Routes(WorkflowRow row) =>
        Derived.TryGetValue(row.Id, out WorkflowRoute? route)
            ? row.Routes.Append(route)
            : row.Routes;

    internal ControlFlow(WorkflowDesign graph)
    {
        Dictionary<string, WorkflowRow> rows = graph.Rows.ToDictionary(row => row.Id);
        Dictionary<string, List<string>> incoming =
            rows.Keys.ToDictionary(id => id, _ => new List<string>());
        Forward = rows.Values.ToDictionary(
            row => row.Id,
            row => row.Routes
                .Select(route => route.To!)
                .Where(id => id != Exit)
                .Distinct()
                .ToArray());
        foreach ((string id, string[] successors) in Forward)
            foreach (string next in successors)
            {
                if (!incoming.TryGetValue(next, out List<string>? sources))
                    throw new InvalidDataException($"Unknown destination from {id}.");
                sources.Add(id);
            }
        Predecessors = incoming.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray());
        Sort(incoming);
        InferContinuations(rows);
        IdentifySettlement(rows);
    }

    private void Sort(Dictionary<string, List<string>> incoming)
    {
        Dictionary<string, int> degree =
            incoming.ToDictionary(pair => pair.Key, pair => pair.Value.Count);
        var ready = new Queue<string>(
            degree.Where(pair => pair.Value == 0).Select(pair => pair.Key));
        while (ready.TryDequeue(out string? id))
        {
            Order.Add(id);
            foreach (string next in Forward[id])
                if (--degree[next] == 0)
                    ready.Enqueue(next);
        }
        if (Order.Count != incoming.Count)
            throw new InvalidDataException(
                "Explicit scheduling requires an acyclic graph. "
                    + "Use a callable Loop for iteration.");
    }

    private void InferContinuations(Dictionary<string, WorkflowRow> rows)
    {
        // First project only application edges. In reverse order the nearest common
        // post-dominator has the largest set (all the others are its strict suffix).
        Dictionary<string, HashSet<string>> application = new() { [Exit] = [Exit] };
        Guaranteed[Exit] = [Exit];
        foreach (string id in Order.AsEnumerable().Reverse())
        {
            WorkflowRow row = rows[id];
            WorkflowRoute[] choices = row.Routes
                .Where(route => route.Id is not ("operational" or "failed"))
                .ToArray();
            HashSet<string> common = Common(choices, application);
            if (choices.Length > 1 && row.Kind != "Parallel" && choices.Length == row.Routes.Length)
            {
                string boundary = common.MaxBy(next => application[next].Count)!;
                AddBypass(id, boundary, rows);
            }
            common.Add(id);
            application[id] = common;
            // Join guarantees include every explicit handler and inferred bypass.
            Guaranteed[id] = Common(Routes(row), Guaranteed);
            Guaranteed[id].Add(id);
        }

        MapParallelContexts(rows);
    }

    private void MapParallelContexts(Dictionary<string, WorkflowRow> rows)
    {
        foreach (string fork in Order.Where(id => rows[id].Kind == "Parallel"))
        {
            WorkflowRoute[] arms = rows[fork]
                .Routes.Where(r => r.Id is not ("failed" or "operational"))
                .ToArray();
            string? end = Order.FirstOrDefault(
                id =>
                rows[id].Kind is "Race" or "Join" or "Wait for settlement"
                && arms.All(a => Guaranteed[a.To!].Contains(id)));
            if (end == null || !Convergences.TryAdd(end, fork))
                throw new InvalidDataException(
                    $"{fork} · Return may execute while another parallel branch remains "
                        + "active. Multiple execution paths require an explicit Merge for "
                        + "mutually exclusive alternatives or Join for parallel branches.");
            string prefix = ContextPaths.GetValueOrDefault(fork) ?? "";
            Forks[fork] = arms.Select(a => prefix + "/" + fork + "/" + a.Id).ToArray();
            for (int i = 0; i < arms.Length; i++)
            {
                MapArm(arms[i].To!, end, fork, prefix, Forks[fork][i]);
            }
        }
    }

    private void MapArm(string start, string end, string fork, string prefix, string path)
    {
        HashSet<string> visited = [];
        Stack<string> pending = new();
        pending.Push(start);
        while (pending.TryPop(out string? id))
        {
            if (id == end || !visited.Add(id))
                continue;
            if ((ContextPaths.GetValueOrDefault(id) ?? "") != prefix)
                throw new InvalidDataException(
                    $"{fork} · Parallel context overlaps at {id} before {end}.");
            ContextPaths[id] = path;
            foreach (string next in Forward[id])
                pending.Push(next);
        }
    }

    private void AddBypass(
        string id,
        string boundary,
        Dictionary<string, WorkflowRow> rows)
    {
        if (boundary != Exit && rows[boundary].Kind is "Join" or "Race")
            throw new InvalidDataException(
                $"{id} · Cannot bypass alternatives into {boundary}. "
                + $"Converge them with Merge before {rows[boundary].Kind}.");
        // Grants attenuate inherited authority. If any bypassed route limits
        // access, no selection has authorised carrying resources across it.
        bool restricted = boundary != Exit && RestrictsAccess(id, boundary, rows);
        Derived.Add(
            id,
            new("operational", "Implicit propagation", boundary, restricted ? [] : null));
        if (boundary != Exit && !Forward[id].Contains(boundary))
        {
            Forward[id] = [.. Forward[id], boundary];
            Predecessors[boundary] = [.. Predecessors[boundary], id];
        }
    }

    private void IdentifySettlement(Dictionary<string, WorkflowRow> rows)
    {
        // A Race may have a different mandatory wait on each winning route.
        // If a bypass crosses those waits, settle at the source before delivery.
        if (!rows.Values.Any(row => row.Kind == "Race"))
            return;
        HashSet<string> waits = GuaranteedWaits(rows);
        HashSet<string> outstanding = [];
        foreach (string id in Order)
        {
            if (rows[id].Kind == "Wait for settlement"
                || rows[id].Kind != "Race" && !outstanding.Contains(id))
                continue;
            foreach (WorkflowRoute edge in rows[id].Routes)
                outstanding.Add(edge.To!);
            if (!Derived.TryGetValue(id, out WorkflowRoute? route))
                continue;
            if (waits.Contains(route.To!))
                outstanding.Add(route.To!);
            else
                RequiresSettlement.Add(id);
        }
    }

    private HashSet<string> GuaranteedWaits(Dictionary<string, WorkflowRow> rows)
    {
        HashSet<string> waits = [];
        foreach (string id in Order.AsEnumerable().Reverse())
            if (rows[id].Kind == "Wait for settlement"
                || rows[id].Routes.All(edge => waits.Contains(edge.To!)))
                waits.Add(id);
        return waits;
    }

    private static bool RestrictsAccess(
        string entry,
        string boundary,
        Dictionary<string, WorkflowRow> rows)
    {
        var pending = new Stack<string>();
        pending.Push(entry);
        HashSet<string> seen = [];
        while (pending.TryPop(out string? id))
        {
            if (id == boundary || !seen.Add(id))
                continue;
            foreach (WorkflowRoute route in rows[id].Routes
                .Where(route => route.Id != "operational"))
            {
                if (route.Grants != null)
                    return true;
                if (route.To != Exit)
                    pending.Push(route.To!);
            }
        }
        return false;
    }

    private static HashSet<string> Common(
        IEnumerable<WorkflowRoute> routes,
        Dictionary<string, HashSet<string>> sets)
    {
        HashSet<string>? result = null;
        foreach (WorkflowRoute route in routes)
        {
            if (result == null)
                result = new(sets[route.To!]);
            else
                result.IntersectWith(sets[route.To!]);
        }
        return result ?? [Exit];
    }
}
