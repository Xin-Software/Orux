using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;
using Xunit;

namespace Orux.Tests;

public sealed class WorkflowSchedulingTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static JsonElement Json(string text) => JsonSerializer.Deserialize<JsonElement>(text);
    private static Catalog Catalog()
    {
        var catalog = new Catalog();
        foreach (var kind in new[] { "Workflow Input", "Return", "Merge", "Join", "Text input" })
            catalog.RegisterActivity(new(kind, [], ["done"], [], [], NativeType: "Test." + kind.Replace(" ", "")));
        catalog.RegisterActivity(new("Parallel", [], [], [], [], DynamicExits: true, NativeType: "Test.Parallel"));
        catalog.RegisterActivity(new("Set variable", ["text", "op", "variable", "variableScope"], ["done"], [], ["result"], NativeType: "Test.SetVariable"));
        catalog.RegisterActivity(new("Condition", ["op"], ["true", "false"], [], [], NativeType: "Test.Condition"));
        return catalog;
    }

    private static WorkflowDesign Parallel() => new("explicit-join", "Explicit Join", "entry", [
        new("entry", "Input", "Workflow Input", "", [new("done", "Continue", "fork")]),
        new("fork", "Parallel", "Parallel", "", [new("left", "Left", "left"), new("right", "Right", "right")]),
        new("left", "Left", "Text input", "Left?", [new("done", "Done", "join")]),
        new("right", "Right", "Text input", "Right?", [new("done", "Done", "join")]),
        new("join", "Join", "Join", "", [new("done", "Done", "ret")]),
        new("ret", "Return", "Return", "", [new("done", "Done", "$finish")],
            Value: new("template", Json("\"{{ports.left.done}} / {{ports.right.done}}\"")), Outcome: "done")
    ], Callable: new("Join two questions", new("schema", Contract: Json("""{"type":"boolean"}""")), [],
        [new("done", "Done", Json("""{"type":"string"}"""))]), Data: new(2, []), Scheduling: "explicit");

    [Fact]
    public void RecoveryVariableReadsConflictWithParallelWrites()
    {
        var graph = Parallel();
        graph = graph with
        {
            Data = new(2, [new("shared", "run", Json("{\"type\":\"string\"}"), Json("\"initial\""))]),
            Rows = graph.Rows.Select(r => r.Id == "left"
                ? r with { Kind = "Set variable", Variable = "shared", Op = "set", Value = new("literal", Json("\"updated\"")) }
                : r.Id == "right" ? r with { RecoveryInput = new("reference", Source: "vars.shared") } : r).ToArray()
        };
        Assert.Contains(graph.Check(Catalog()), e => e.Contains("Concurrent branches access the same variable"));
        graph = graph with { Rows = graph.Rows.Select(r => r with { RecoveryInput = null }).ToArray() };
        Assert.DoesNotContain(graph.Check(Catalog()), e => e.Contains("Concurrent branches access the same variable"));
    }

    [Fact]
    public void ExplicitJoinMakesBothInputsAvailableAndPinsNativeMetadata()
    {
        var graph = Parallel();
        var catalog = Catalog();
        Assert.Empty(graph.Check(catalog));
        var body = JsonNode.Parse(graph.Native(catalog))!;
        var nodes = body["root"]!["activities"]!.AsArray();
        Assert.Equal("Merge", nodes.Single(n => (string?)n!["id"] == "join")!["customProperties"]!["mergeMode"]!.GetValue<string>());
        Assert.Equal("Cascade", nodes.Single(n => (string?)n!["id"] == "left")!["customProperties"]!["mergeMode"]!.GetValue<string>());
        var restored = WorkflowDesign.Read(Json(body.ToJsonString()), catalog);
        Assert.True(restored.UsesExplicitScheduling);
        Assert.Empty(restored.Check(catalog));
        nodes.Single(n => (string?)n!["id"] == "join")!["customProperties"]!["mergeMode"] = "Race";
        Assert.Throws<InvalidDataException>(() => WorkflowDesign.Read(Json(body.ToJsonString()), catalog));
    }

    [Fact]
    public void ExclusiveOperationalAndSuccessfulEdgesRequireMergeBeforeStrictJoin()
    {
        var graph = Parallel();
        var unsafeGraph = graph with
        {
            Rows = graph.Rows.Select(row => row.Id == "left"
            ? row with { Routes = [.. row.Routes, new("operational", "Propagate", "join")] } : row).ToArray()
        };
        Assert.Contains(unsafeGraph.Check(Catalog()), error => error.Contains("Mutually exclusive outcomes"));
        var merged = unsafeGraph with
        {
            Rows = [.. unsafeGraph.Rows.Select(row => row.Id == "left"
            ? row with { Routes = row.Routes.Select(route => route with { To = "merge-left" }).ToArray() } : row),
            new("merge-left", "Merge", "Merge", "", [new("done", "Done", "join")])]
        };
        Assert.Empty(merged.Check(Catalog()));
    }

    [Theory]
    [InlineData("Merge", "mutually exclusive")]
    [InlineData("Text input", "explicit Merge")]
    public void ParallelPathsCannotUseAlternativeOrImplicitConvergence(string kind, string diagnostic)
    {
        var graph = Parallel();
        graph = graph with { Rows = graph.Rows.Select(r => r.Id == "join" ? r with { Kind = kind } : r).ToArray() };
        Assert.Contains(graph.Check(Catalog()), e => e.Contains(diagnostic));
    }

    [Fact]
    public void AlternativesNeedMergeAndDoNotGuaranteeEitherBranchValue()
    {
        var graph = Parallel();
        graph = graph with
        {
            Rows = graph.Rows.Select(r => r.Id switch
        {
            "fork" => r with
            {
                Kind = "Condition",
                Op = "equals",
                Value = new("reference", Source: "ports.entry.done"),
                Right = new("literal", Json("true")),
                Routes = [new("true", "Yes", "left"), new("false", "No", "right"), new("operational", "Propagate", "join")]
            },
            "join" => r with { Kind = "Merge" },
            "ret" => r with { Value = new("literal", Json("\"Merged\"")) },
            _ => r
        }).ToArray()
        };
        Assert.Empty(graph.Check(Catalog()));
        var unsafeValue = graph with { Rows = graph.Rows.Select(r => r.Id == "ret" ? r with { Value = new("reference", Source: "ports.left.done") } : r).ToArray() };
        Assert.Contains(unsafeValue.Check(Catalog()), e => e.Contains("not available"));
        var strict = graph with { Rows = graph.Rows.Select(r => r.Id == "join" ? r with { Kind = "Join" } : r).ToArray() };
        Assert.Contains(strict.Check(Catalog()), e => e.Contains("guaranteed contribution"));
    }

    [Fact]
    public void AlternativesInferAnOperationalContinuationWithoutAnApplicationPayload()
    {
        var graph = Parallel();
        graph = graph with
        {
            Rows = [graph.Rows[0], graph.Rows[1] with
        {
            Kind = "Condition", Op = "equals", Value = new("reference", Source:"ports.entry.done"), Right = new("literal", Json("true")),
            Routes = [new("true", "Yes", "left"), new("false", "No", "right"), new("operational", "Propagate", "op-return")]
        }, graph.Rows[2], graph.Rows[3], graph.Rows[4] with { Kind = "Merge" }, graph.Rows[5] with { Value = new("literal", Json("{}")) },
            new("op-return", "Propagate", "Return", "", [new("done", "Done", "$finish")])
        ]
        };
        // A literal Return still has to satisfy its successful contract.
        graph = graph with { Rows = graph.Rows.Select(r => r.Id == "ret" ? r with { Value = new("literal", Json("\"merged\"")) } : r).ToArray() };
        Assert.Empty(graph.Check(Catalog()));
        var missing = graph with { Rows = graph.Rows.Where(r => r.Id != "op-return").Select(r => r.Id == "fork" ? r with { Routes = r.Routes.Where(e => e.Id != "operational").ToArray() } : r).ToArray() };
        Assert.Empty(missing.Check(Catalog()));
        Assert.Equal("join", ControlFlow.For(missing).Derived["fork"].To);
        var unsafeReturn = graph with { Rows = graph.Rows.Select(r => r.Id == "left" ? r with { Routes = [new("done", "Continue", "op-return")] } : r).ToArray() };
        Assert.Contains(unsafeReturn.Check(Catalog()), e => e.Contains("guaranteed operational continuation"));
    }

    [Fact]
    public void ExplicitSchedulingRejectsUnqualifiedCyclesAndPrematureReturns()
    {
        var graph = Parallel();
        var cyclic = graph with { Rows = graph.Rows.Select(r => r.Id == "join" ? r with { Routes = [new("done", "Again", "fork")] } : r).ToArray() };
        Assert.Contains(WorkflowConnections.Validate(cyclic, Catalog()), e => e.Contains("acyclic"));
        var premature = graph with { Rows = graph.Rows.Where(r => r.Id != "join").Select(r => r.Id is "left" or "right" ? r with { Routes = [new("done", "Done", "ret")] } : r).ToArray() };
        Assert.Contains(premature.Check(Catalog()), e => e.Contains("explicit Merge"));
        Assert.Contains((graph with { Scheduling = null }).Check(Catalog()), e => e.Contains("explicit scheduling"));
    }

    [Fact]
    public void AllFiveNodeDagsAgreeWithPathEnumerationInBothDeclarationOrders()
    {
        // Ten possible forward edges. Empty successor sets denote independent Returns.
        for (var mask = 0; mask < 1024; mask++)
        {
            var bit = 0;
            var rows = new List<WorkflowRow>();
            for (var start = 0; start < 5; start++)
            {
                List<WorkflowRoute> edges = [];
                for (var end = start + 1; end < 5; end++)
                    if ((mask & (1 << bit++)) != 0)
                        edges.Add(new($"p{end}", "Option", end.ToString()));
                rows.Add(new(start.ToString(), "Node", edges.Count == 0 ? "Return" : "Choice", "",
                    edges.Count == 0 ? [new("done", "Done", "$finish")] : edges.ToArray()));
            }
            IEnumerable<string[]> Paths(string id)
            {
                if (id == "$finish") yield return [id];
                else
                    foreach (var edge in rows[int.Parse(id)].Routes)
                        foreach (var path in Paths(edge.To!))
                            yield return [id, .. path];
            }
            var graph = Parallel() with { Rows = rows.ToArray() };
            var reversed = graph with
            {
                Rows = rows.AsEnumerable().Reverse().Select(row =>
                row with { Routes = row.Routes.Reverse().ToArray() }).ToArray()
            };
            foreach (var flow in new[] { ControlFlow.For(graph), ControlFlow.For(reversed) })
                foreach (var row in rows)
                {
                    var paths = Paths(row.Id).ToArray();
                    var common = paths[0].Where(id => paths.All(path => path.Contains(id))).ToArray();
                    Assert.True(flow.Guaranteed[row.Id].SetEquals(common));
                    if (row.Routes.Length > 1) Assert.Equal(common[1], flow.Derived[row.Id].To);
                    else Assert.False(flow.Derived.ContainsKey(row.Id));
                }
        }
    }

    [Fact]
    public void NestedBypassesArePinnedAndDoNotConferRouteAuthority()
    {
        var graph = Parallel();
        var split = graph.Rows[1] with
        {
            Kind = "Condition",
            Op = "equals",
            Value = new("reference", Source: "ports.entry.done"),
            Right = new("literal", Json("true")),
            Routes = [new("true", "Yes", "inner"), new("false", "No", "right", ["tool/private"])]
        };
        graph = graph with
        {
            Rows = [graph.Entry, split, split with { Id = "inner", Routes = [new("true", "Yes", "left"), new("false", "No", "close")] },
                graph.Rows[2] with { Routes = [new("done", "Done", "close")] }, graph.Rows[3],
                new("close", "Close", "Merge", "", [new("done", "Done", "join")]),
                graph.Rows[4] with { Kind = "Merge" }, graph.Rows[5] with { Value = new("literal", Json("\"ok\"")) }]
        };
        var catalog = Catalog();
        Assert.Empty(graph.Check(catalog));
        var flow = ControlFlow.For(graph);
        Assert.Equal("close", flow.Derived["inner"].To);
        Assert.Equal("join", flow.Derived["fork"].To);
        Assert.Empty(flow.Derived["fork"].Grants!);
        var native = JsonNode.Parse(graph.Native(catalog))!;
        var restored = WorkflowDesign.Read(Json(native.ToJsonString()), catalog);
        Assert.All(restored.Rows, row => Assert.DoesNotContain(row.Routes, route => route.Id == "operational"));
        var connection = native["root"]!["connections"]!.AsArray().First(edge => (string?)edge!["source"]!["port"] == "operational");
        native["root"]!["connections"]!.AsArray().Remove(connection);
        Assert.Throws<InvalidDataException>(() => WorkflowDesign.Read(Json(native.ToJsonString()), catalog));
        native["root"]!["connections"]!.AsArray().Add(connection);
        connection!["target"]!["activity"] = "left";
        Assert.Throws<InvalidDataException>(() => WorkflowDesign.Read(Json(native.ToJsonString()), catalog));
    }

    [Fact]
    public void RecoveryCannotAssumeAnotherJoinInputSucceeded()
    {
        var graph = Parallel();
        graph = graph with
        {
            Rows = [.. graph.Rows.Select(row => row.Id == "join" ? row with { Routes = [new("done", "Done", "recover")] } :
                row.Id == "ret" ? row with { Value = new("reference", Source: "ports.recover.done") } : row),
                new("recover", "Recover", "Text input", "", [new("done", "Done", "ret")],
                    Value: new("reference", Source: "ports.left.done"), RecoveryInput: new("reference", Source: "ports.right.done"))]
        };
        Assert.Contains(graph.Check(Catalog()), error => error.Contains("not available on every recovery path"));
    }

    [Fact]
    public void RecoveryAddRequiresAnInitialValueEvenWhenAnEarlierAssignmentWasActivated()
    {
        var graph = Parallel();
        var number = Json("""{"type":"integer"}""");
        var set = new WorkflowRow("fork", "Assign", "Set variable", "", [new("done", "Done", "increment")],
            Value: new("literal", Json("1")), Variable: "count", Op: "set");
        graph = graph with
        {
            Data = new(2, [new("count", "run", number)]),
            Rows = [graph.Entry, set, set with { Id = "increment", Op = "add", RecoveryInput = new("literal", Json("2")),
                Routes = [new("done", "Done", "ret")] }, graph.Rows[^1] with { Value = new("literal", Json("\"ok\"")) }]
        };
        Assert.Contains(graph.Check(Catalog()), error => error.Contains("initialised non-null numeric variable"));
        Assert.Empty((graph with { Data = new(2, [new("count", "run", number, Json("0"))]) }).Check(Catalog()));
        // The explicit handler excludes failed assignments from the path to add.
        graph = graph with
        {
            Rows = [graph.Entry, set with { Routes = [.. set.Routes, new("operational", "Failed", "stop")] },
                .. graph.Rows.Skip(2), new("stop", "Stop", "Return", "", [new("done", "Done", "$finish")])]
        };
        Assert.Empty(graph.Check(Catalog()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RecoveryChecksTrustedArgumentsAndModelBindings(bool argument)
    {
        var catalog = Catalog();
        var tool = new CallableWorkflow("review", "review", "v1", "Review", new("schema", Contract:
            Json("""{"type":"object","properties":{"name":{"type":"string"}},"required":["name"],"additionalProperties":false}""")),
            [], [new("done", "Done", Json("""{"type":"string"}"""))]);
        catalog.RegisterCallable(tool);
        var source = new ValueBinding("reference", Source: "ports.left.done");
        var agent = new WorkflowRow("reviewer", "Review", "Managed Agent", "", [new("done", "Done", "ret")],
            Value: source, RecoveryInput: new("literal", Json("\"replacement\"")),
            Tools: [tool.Binding], ToolRevisions: new() { [tool.Binding] = catalog.ToolRevision(tool.Binding)! },
            ToolArguments: argument ? new() { [tool.Binding] = new() { ["name"] = source } } : null,
            InferenceSettings: argument ? null : new() { ["model"] = source });
        var typed = new TypedWorkflow(Parallel(), catalog);
        var error = Assert.Throws<InvalidDataException>(() => typed.Check(agent, ["ports.left.done"], []));
        Assert.Contains("not available on every recovery path", error.Message);
        typed.Check(agent, ["ports.left.done"], ["ports.left.done"]);
    }

    [Fact]
    public void InferredDeliveryCanCarryAnOutstandingRaceAcrossNestedAlternatives()
    {
        // The first bypass skips both waits. Its destination guarantees another
        // authored wait, but a later Choice can bypass that wait as well.
        WorkflowRow Step(string id, string kind, params string[] targets) =>
            new(id, id, kind, "", targets.Select((target, i) => new WorkflowRoute("p" + i, "Route", target)).ToArray());
        var flow = new ControlFlow(Parallel() with
        {
            Rows = [Step("race", "Race", "a", "b"), Step("a", "Wait for settlement", "merge"),
                Step("b", "Wait for settlement", "merge"), Step("merge", "Merge", "choice"),
                Step("choice", "Choice", "c", "d"), Step("c", "Wait for settlement", "end"),
                Step("d", "Wait for settlement", "end"), Step("end", "Merge", "ret"), Step("ret", "Return", "$finish")]
        });
        Assert.Equal("choice", Assert.Single(flow.RequiresSettlement));
    }

    [Theory]
    [InlineData("linear")]
    [InlineData("wide")]
    [InlineData("nested")]
    [InlineData("repeated")]
    [InlineData("parallel")]
    [InlineData("mixed")]
    public void RepresentativePlansArePublishableAndReused(string shape)
    {
        var graph = Parallel();
        var catalog = Catalog();
        catalog.RegisterActivity(new("Choice", ["text"], [], [], [], DynamicExits: true, NativeType: "Test.Choice"));
        List<WorkflowRow> rows = [graph.Rows[^1] with { Value = new("literal", Json("\"ok\"")) }];
        var port = new WorkflowPortValue(Json("""{"type":"null"}"""), Json("null"));
        string Step(string kind, string target)
        {
            var id = "n" + rows.Count;
            rows.Add(new(id, id, kind, kind == "Text input" ? "?" : "", [new("done", "Done", target)]));
            return id;
        }
        string Split(string kind, params string[] targets)
        {
            var id = "n" + rows.Count;
            rows.Add(new(id, id, kind, kind == "Choice" ? "?" : "", targets.Select((target, i) =>
                new WorkflowRoute("p" + i, "Option " + i, target, Output: kind == "Choice" ? port : null)).ToArray()));
            return id;
        }
        string Region(int depth, string next)
        {
            if (depth == 0) return next;
            var close = Step("Merge", next);
            return Split("Choice", Region(depth - 1, close), close);
        }
        var start = "ret";
        if (shape == "wide")
        {
            var close = Step("Merge", start);
            start = Split("Choice", Enumerable.Range(0, 16).Select(_ => Step("Text input", close)).ToArray());
        }
        if (shape == "nested") start = Region(12, start);
        if (shape == "linear")
            for (var i = 0; i < 32; i++) start = Step("Text input", start);
        if (shape == "repeated")
            for (var i = 0; i < 12; i++) start = Region(1, start);
        if (shape is "parallel" or "mixed")
            for (var i = 0; i < (shape == "parallel" ? 7 : 3); i++)
            {
                var join = Step("Join", start);
                start = Split("Parallel", Region(shape == "mixed" ? 2 : 0, Step("Text input", join)), Step("Text input", join));
            }
        rows.Add(graph.Entry with { Routes = [new("done", "Done", start)] });
        graph = graph with { Rows = rows.ToArray() };
        Assert.Empty(graph.Check(catalog));
        Assert.True(System.Text.Encoding.UTF8.GetByteCount(graph.Native(catalog)) <= 32768);
        Assert.Same(ControlFlow.For(graph), ControlFlow.For(graph));
        if (Environment.GetEnvironmentVariable("ORUX_MEASURE_FLOW") != "1") return;
        void Measure(string label, Func<object> work)
        {
            for (var i = 0; i < 50; i++) work();
            var startBytes = GC.GetAllocatedBytesForCurrentThread();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (var i = 0; i < 500; i++) work();
            var bytes = GC.GetAllocatedBytesForCurrentThread() - startBytes;
            output.WriteLine($"{shape} {rows.Count} {label} {clock.Elapsed.TotalMicroseconds / 500:F1} us {bytes / 500} B");
        }
        var baseline = GC.GetTotalMemory(true);
        var plans = Enumerable.Range(0, 500).Select(_ => new ControlFlow(graph)).ToArray();
        output.WriteLine($"{shape} retained estimate {(GC.GetTotalMemory(true) - baseline) / plans.Length} B");
        GC.KeepAlive(plans);
        Measure("analysis", () => new ControlFlow(graph));
        Measure("validation", () => graph.Check(catalog));
        Measure("cached", () => ControlFlow.For(graph));
    }
}
