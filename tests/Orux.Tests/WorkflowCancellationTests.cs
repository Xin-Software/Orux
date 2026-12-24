using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;
using Orux.Workflows;
using Xunit;

namespace Orux.Tests;

/// <summary>Verifies cancellation and race contracts during workflow validation.</summary>
public sealed class WorkflowCancellationTests
{
    private static JsonElement Json(string text) => JsonSerializer.Deserialize<JsonElement>(text);
    private static Catalog Catalog()
    {
        var catalog = new Catalog();
        foreach (string kind in new[]
        {
            "Workflow Input", "Return", "Cancel", "Text input", "Wait for settlement"
        })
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
            "Race",
            [],
            [],
            [],
            [],
            DynamicExits: true,
            NativeType: "Test.Race"
        )
        );
        catalog.RegisterActivity(
            new(
            "Parallel",
            [],
            [],
            [],
            [],
            DynamicExits: true,
            NativeType: "Test.Parallel"
        )
        );
        return catalog;
    }

    private static WorkflowDesign Design() => new(
        "cancel",
        "Cancel",
        "entry",
        [
        new("entry", "Input", "Workflow Input", "", [new("done", "Continue", "cancel")]),
        new("cancel", "Cancel", "Cancel", "", [new("done", "Continue", "ret")]),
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
            "literal",
            Json(
            "null"
        )
        ),
            Outcome: "done"
        )
    ],
        Callable: new(
        "Cancellation",
        new(
        "schema",
        Contract: Json(
        """{"type":"null"}"""
    )
    ),
        [],
        [new(
        "done",
        "Done",
        Json(
        """{"type":"null"}"""
    )
    )]
    ),
        Data: new(
        2,
        []
    ),
        Scheduling: "explicit"
    );

    /// <summary>Rejects a missing native operation before the activity can run.</summary>
    [Fact]
    public void CancellationSourceRequiresNativeOperation()
    {
        Catalog catalog = Catalog();
        WorkflowDesign graph = Design();
        var question = new WorkflowRow(
            "question",
            "Question",
            "Text input",
            "Continue?",
            [new("done", "Done", "ret")],
            CancellationSources: ["cancel"]
        );
        WorkflowRow cancel = graph.Rows[1] with { Routes = [new("done", "Done", "question")] };
        graph = graph with { Rows = [graph.Entry, cancel, question, graph.Rows[2]] };
        Assert.Empty(graph.Check(catalog));
        WorkflowRevision revision = WorkflowRevision.Read(WorkflowRevision.Create(graph, catalog));
        JsonNode body = JsonNode.Parse(revision.Compile(catalog))!;
        revision.Verify(WorkflowCompiler.Render(body));
        JsonObject activity = body["root"]!["activities"]![2]!.AsObject();
        Assert.True(activity.Remove("operation"));
        Assert.Throws<InvalidDataException>(() => revision.Verify(WorkflowCompiler.Render(body)));
    }

    /// <summary>Rejects invalid sources and cancellation on execution boundaries.</summary>
    [Theory]
    [InlineData("ret", "cancel")]
    [InlineData("cancel", "cancel")]
    [InlineData("cancel", "unknown")]
    public void CancellationCannotBeFabricatedOrAppliedToBoundaries(string activity, string source)
    {
        WorkflowDesign graph = Design();
        Assert.Empty(graph.Check(Catalog()));
        graph = graph with
        {
            Rows = graph.Rows.Select(
            r => r.Id == activity ? r with { CancellationSources = [source] } : r
        ).ToArray()
        };
        Assert.Contains(graph.Check(Catalog()), e => e.Contains("distinct cancellation sources"));
    }

    /// <summary>Checks independent race outcomes and rejects cyclic outcome discovery.</summary>
    [Fact]
    public void RaceContractsAreIndependentAndCyclicContractDiscoveryIsBounded()
    {
        WorkflowDesign graph = Design() with
        {
            Rows = [
            new("text", "Text", "Text input", "", [new("done", "Done", "race")]),
            new(
                "count",
                "Count",
                "Text input",
                "",
                [new(
                "done",
                "Done",
                "race"
            )],
                ResponseSchema: Json(
                """{"type":"integer"}"""
            )
            ),
            new("race", "Race", "Race", "", [])
        ]
        };
        var typed = new TypedWorkflow(graph, Catalog());
        WorkflowOutcome[] ports = typed.DeclaredOutcomes(graph.Rows[2]);
        Assert.Equal(
            new[] { "string", "integer" },
            ports.Select(
            p => p.Schema.GetProperty(
            "type"
        ).GetString()
        )
        );
        Assert.Equal(WorkflowOutcome.PortId("race", "text"), ports[0].Id);
        Assert.Throws<InvalidDataException>(() => typed.SourceSchema("race"));
        WorkflowDesign cyclic = graph with
        {
            Rows = [
            new("first", "First", "Race", "", [new("done", "Done", "second")]),
            new("second", "Second", "Race", "", [new("done", "Done", "first")])
        ]
        };
        Assert.Throws<InvalidDataException>(
            () => new TypedWorkflow(
            cyclic,
            Catalog()
        ).DeclaredOutcomes(
            cyclic.Rows[
            0
        ]
        )
        );
    }
}
