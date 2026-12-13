namespace Orux.Core;

internal static class WorkflowConnections
{
    internal static IEnumerable<string> Validate(WorkflowDesign graph, Catalog catalog, Action<WorkflowRow, HashSet<string>>? inspect = null, bool recovery = false)
    {
        var rows = graph.Rows.ToDictionary(r => r.Id);
        ControlFlow flow;
        try { flow = ControlFlow.For(graph); }
        catch (InvalidDataException error) { return [error.Message]; }
        var forward = flow.Forward;
        var predecessors = flow.Predecessors;
        HashSet<string> Reach(string start, string stop)
        {
            HashSet<string> seen = [];
            Stack<string> todo = new();
            todo.Push(start);
            while (todo.TryPop(out var id))
                if (id != stop && seen.Add(id))
                    foreach (var next in forward[id])
                        todo.Push(next);
            return seen;
        }
        Dictionary<string, HashSet<string>> before = [];
        Dictionary<string, HashSet<string>> unconditional = [];
        var groups = new Dictionary<string, List<string[]>>();
        Dictionary<string, List<HashSet<string>>> arms = [];
        Dictionary<string, List<HashSet<string>>> concurrent = [];
        // Race emits one activation even while losers remain live. Treat output
        // alternatives as exclusive, retaining the wider write-conflict check.
        Dictionary<string, List<HashSet<string>>> activations = [];
        foreach (var fork in graph.Rows.Where(r => r.Kind == "Parallel"))
        {
            var forkRoutes = fork.Routes.Where(r => r.Id is not ("failed" or "operational")).ToArray();
            var branches = forkRoutes
                .Select(r => r.To == "$finish" ? [] : Reach(r.To!, fork.Id))
                .ToList();
            arms[fork.Id] = branches;
            concurrent[fork.Id] = branches;
            var outside = Reach(graph.Start, fork.Id);
            var winner = flow.Order.FirstOrDefault(id => rows[id].Kind == "Race" &&
                forkRoutes.All(route => flow.Guaranteed[route.To!].Contains(id)));
            if (winner != null) activations[fork.Id] = forkRoutes.Select(route => Reach(route.To!, winner)).ToList();
            foreach (
                var join in rows.Keys.Where(id =>
                    predecessors[id].Length > 1
                    && rows[id].Kind == "Join"
                    && id != fork.Id
                    && !outside.Contains(id)
                )
            )
            {
                if (forkRoutes.Any(r => !flow.Guaranteed[r.To!].Contains(join)))
                    continue;
                var incoming = forkRoutes
                    .Select(r =>
                        r.To == join
                            ? new[] { fork.Id }
                            : Reach(r.To!, join).Intersect(predecessors[join]).ToArray()
                    )
                    .ToList();
                if (
                    incoming.All(g => g.Length > 0)
                    && incoming.SelectMany(g => g).Distinct().Count() == predecessors[join].Length
                    && incoming.Sum(group => group.Length) == predecessors[join].Length
                )
                {
                    groups[join] = incoming;
                    var untilJoin = forkRoutes.Select(r => Reach(r.To!, join)).ToList();
                    if (untilJoin.Sum(a => a.Count) < concurrent[fork.Id].Sum(a => a.Count))
                        concurrent[fork.Id] = untilJoin;
                }
            }
        }
        // Successful execution and recovery have different must-facts. A single
        // continuation can carry either case. A selected alternative proves success.
        var initial = graph.Data!.Variables.Where(v => v.InitialValue.ValueKind != System.Text.Json.JsonValueKind.Undefined)
            .Select(v => v.Key).ToArray();
        foreach (var id in flow.Order)
        {
            before[id] = new(initial);
            unconditional[id] = new(initial);
            foreach (var group in groups.GetValueOrDefault(id) ?? [predecessors[id]])
            {
                if (group.Length == 0) continue;
                List<HashSet<string>> ordinary = [];
                List<HashSet<string>> all = [];
                foreach (var source in group)
                {
                    var producer = rows[source];
                    var success = producer.RecoveryInput == null ? before[source] : unconditional[source];
                    foreach (var edge in flow.Routes(producer).Where(route => route.To == id))
                    {
                        var selected = TypedWorkflow.OnOutcome(producer, edge.Id, success);
                        ordinary.Add(selected);
                        var successOnly = edge.Id != "operational" && (producer.Kind == "Workflow Input" ||
                            flow.Derived.ContainsKey(source) || producer.Routes.Any(route => route.Id == "operational"));
                        all.Add(successOnly ? selected : unconditional[source]);
                    }
                }
                // Alternative predecessors intersect. Strict Join groups contribute together.
                var successful = ordinary.Where(edge => !edge.Contains("$operational")).ToArray();
                before[id].UnionWith(Intersect(successful.Length == 0 ? ordinary : successful));
                unconditional[id].UnionWith(Intersect(all));
            }
        }

        static HashSet<string> Intersect(IEnumerable<HashSet<string>> sets)
        {
            var common = new HashSet<string>(sets.First());
            foreach (var set in sets.Skip(1)) common.IntersectWith(set);
            return common;
        }
        List<string> errors = [];
        if (graph.UsesExplicitScheduling)
        {
            foreach (var row in graph.Rows)
            {
                if (row.Kind == "Race")
                {
                    var inputs = new TypedWorkflow(graph, catalog).RaceInputs(row);
                    if (inputs.Length < 2 || inputs.Select(p => p.Row.Id).Distinct().Count() != inputs.Length)
                        errors.Add($"{row.Id} · Race requires at least two distinct producer activities, each with one connected outcome.");
                    var expected = inputs.Select(p => WorkflowOutcome.PortId(row.Id, p.Row.Id)).ToHashSet();
                    if (!row.Routes.Where(r => r.Id is not ("failed" or "operational")).Select(r => r.Id).ToHashSet().SetEquals(expected))
                        errors.Add($"{row.Id} · Add the independently typed Race outcome ports from contract discovery.");
                    var pending = new Stack<string>(row.Routes.Select(route => route.To!));
                    var checkedPaths = new HashSet<string>();
                    while (pending.TryPop(out var next))
                    {
                        if (next == ControlFlow.Exit) continue;
                        if (!checkedPaths.Add(next) || rows[next].Kind == "Wait for settlement") continue;
                        if (rows[next].Kind == "Return") errors.Add($"{row.Id} · Race selects a winner but does not settle losing work. Use Wait for settlement before Return.");
                        foreach (var route in rows[next].Routes) pending.Push(route.To!);
                    }
                }
                if (row.Kind == "Join" && graph.Rows.Any(source => source.Kind != "Parallel" && source.Routes.Count(route => route.To == row.Id) > 1))
                    errors.Add($"{row.Id} · Mutually exclusive outcomes from one activity cannot each satisfy a strict Join token. Converge those outcomes with Merge before Join.");
                if (row.Kind == "Join" && (!groups.TryGetValue(row.Id, out var incoming) || incoming.Count < 2 || incoming.Any(g => g.Length != 1)))
                    errors.Add($"{row.Id} · Join requires one guaranteed contribution from every parallel branch. Converge conditional alternatives with Merge before Join.");
                if (row.Kind == "Merge" && concurrent.Any(fork => fork.Value.Count(arm => arm.Contains(row.Id)) > 1 &&
                    (!activations.TryGetValue(fork.Key, out var active) || active.Count(arm => arm.Contains(row.Id)) > 1)))
                    errors.Add($"{row.Id} · Merge accepts mutually exclusive paths, not concurrent parallel contributions. Use Join to synchronise parallel branches.");
                if (predecessors[row.Id].Length > 1 && row.Kind is not ("Join" or "Merge" or "Race" or "Wait for settlement"))
                    errors.Add($"{row.Id} · Multiple execution paths require an explicit Merge for alternatives or Join for parallel branches.");
            }
        }
        foreach (var row in graph.Rows)
        {
            inspect?.Invoke(row, recovery ? unconditional[row.Id] : before[row.Id]);
            try { new TypedWorkflow(graph, catalog).Check(row, before[row.Id], unconditional[row.Id]); }
            catch (InvalidDataException e) { errors.Add($"{row.Id} · {e.Message}"); }
        }
        foreach (var (forkId, branches) in arms)
        {
            if (graph.Data != null)
            {
                var parallelRows = concurrent[forkId].Select(branch => branch.Select(id => rows[id]).ToArray()).ToArray();
                for (var i = 0; i < parallelRows.Length; i++)
                {
                    var writes = parallelRows[i].Where(r => r.Kind == "Set variable").Select(r => r.VariableKey()).ToHashSet();
                    foreach (var other in parallelRows.Where((_, index) => index != i).SelectMany(r => r))
                    {
                        var reads = other.Bindings().SelectMany(b => b.Sources());
                        if (writes.Contains(other.VariableKey()) || reads.Any(read => writes.Any(key => read == key || read.StartsWith(key + ".", StringComparison.Ordinal))))
                            errors.Add($"{other.Id} · Concurrent branches access the same variable while one branch writes it.");
                    }
                }
            }
            foreach (var id in flow.Derived.Where(pair => pair.Value.To == ControlFlow.Exit).Select(pair => pair.Key))
                if (branches.Any(arm => arm.Contains(id)) && !branches.All(arm => arm.Contains(id)))
                    errors.Add($"{id} · Operational completion could leave work from {forkId} active. Converge alternatives before synchronisation.");
            if (graph.HasExplicitBoundary && branches.SelectMany((branch, i) => branch
                .Where(id => !branches.All(b => b.Contains(id)) && rows[id].Kind == "Return")).Any())
                errors.Add($"{forkId} · Return may execute while another parallel branch remains active. Synchronise all branches before Return.");

        }
        return errors.Distinct();
    }
}
