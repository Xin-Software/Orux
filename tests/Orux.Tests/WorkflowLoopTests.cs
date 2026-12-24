using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;
using Orux.Workflows;
using Xunit;

namespace Orux.Tests;

/// <summary>Verifies workflow loop contracts and their native representation.</summary>
public sealed class WorkflowLoopTests
{
    private static JsonElement Json(string text) => JsonSerializer.Deserialize<JsonElement>(text);

    /// <summary>Checks carried values and the native structure pinned during publication.</summary>
    [Fact]
    public void LoopChecksCarriedContractAndPinsNativeStructure()
    {
        var catalog = new Catalog();
        foreach (string kind in new[] { "Workflow Input", "Return" })
            catalog.RegisterActivity(
                new(
                kind,
                [],
                ["done"],
                [],
                [],
                NativeType: "Test." + kind.Replace(
                " ",
                ""
            )
            )
            );
        catalog.RegisterActivity(
            new(
            "Loop",
            ["tools"],
            [],
            [],
            [],
            DynamicExits: true,
            NativeType: "Orux.LoopBlock"
        )
        );
        JsonElement integer = Json("""{"type":"integer"}""");
        var target = new CallableWorkflow(
            "body",
            "body",
            "revision",
            "Body",
            new(
            "schema",
            Contract: integer
        ),
            [],
            [new("repeat", "Repeat", integer), new("done", "Done", integer)]
        );
        catalog.RegisterCallable(target);
        string outcome = WorkflowOutcome.PortId("loop", "done");
        var graph = new WorkflowDesign(
            "loop-test",
            "Loop",
            "entry",
            [
            new("entry", "Input", "Workflow Input", "", [new("done", "Continue", "loop")]),
            new(
                "loop",
                "Loop",
                "Loop",
                "",
                [new(
                outcome,
                "Done",
                "ret"
            )],
                Tools: [target.Binding],
                Value: new(
                "reference",
                Source: "ports.entry.done"
            ),
                Loop: new("repeat")
            ),
            new(
                "ret",
                "Return",
                "Return",
                "",
                [new(
                "done",
                "Done",
                "$finish"
            )],
                Value: new(
                "reference",
                Source: "ports.loop." + outcome
            ),
                Outcome: "done"
            )
        ],
            Callable: new(
            "Loop",
            target.Input,
            [],
            [new(
            "done",
            "Done",
            integer
        )]
        ),
            Data: new(
            2,
            []
        ),
            Scheduling: "explicit"
        );
        Assert.Empty(graph.Check(catalog));
        WorkflowRevision revision = WorkflowRevision.Read(WorkflowRevision.Create(graph, catalog));
        JsonNode native = JsonNode.Parse(revision.Compile(catalog))!;
        revision.Verify(WorkflowCompiler.Render(native));
        Assert.Empty(revision.Design.Check(catalog));
        JsonNode loop = native[
            "root"
        ]![
            "activities"
        ]!.AsArray().Single(
            n => (string?)n![
            "id"
        ] == "loop"
        )!;
        Assert.Equal("Elsa.While", (string?)loop["iterations"]!["type"]);
        loop["iterations"]!["condition"]!["expression"]!["type"] = "JavaScript";
        Assert.Throws<InvalidDataException>(() => revision.Verify(WorkflowCompiler.Render(native)));
        WorkflowDesign missing = graph with
        {
            Rows = graph.Rows.Select(
            r => r.Id == "loop" ? r with { Loop = new("unknown") } : r
        ).ToArray()
        };
        Assert.Contains(missing.Check(catalog), e => e.Contains("repeat outcome compatible"));
    }
}
