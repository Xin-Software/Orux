using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Orux.Core;
using Orux.Workflows;
using Xunit;

namespace Orux.Tests;

// Native persistence qualification and a frozen checkpoint comparison baseline.
/// <summary>Tests how native workflow memory stores and restores typed values.</summary>
public sealed class NativeMemoryInvestigationTests
{
    /// <summary>Verifies module discovery exports successful types only.</summary>
    [Fact]
    public async Task ExistingModuleDiscoveryStillExportsSuccessfulTypesOnly()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        new ActivityRegistry(services).AddAuthorableActivity<MemorySchemaModule>();
        await using ServiceProvider provider = services.BuildServiceProvider();
        var catalog = new Catalog();
        AuthoringExtensions.LoadDescriptors(provider, catalog);
        BlockDescriptor descriptor = Assert.Single(catalog.Activities.Values);
        Assert.Equal("integer", descriptor.InputSchema!.Value.GetProperty("type").GetString());
        Assert.Equal("boolean", descriptor.OutputSchema!.Value.GetProperty("type").GetString());
        Assert.DoesNotContain("Operational", descriptor.OutputSchema.Value.GetRawText());
    }

    /// <summary>Only a settled workflow can discard its working memory.</summary>
    [Fact]
    public void TerminalCheckpointPreservesOutcomeAndRaceEvidence()
    {
        var state = new WorkflowState("pin") { Revision = 7 };
        state.Slots["temporary"] = new MemoryBlock();
        state.Shared["temporary"] = JsonSerializer.SerializeToElement(123);
        state.Arrivals["join"] = ["left"];
        state.Properties["Orux:Race:race"] = JsonSerializer.SerializeToElement("winner");
        state.Properties["Orux:Settlement:wait"] = JsonSerializer.SerializeToElement("leader");
        state.Output["operation"] = "terminal";
        Assert.Same(state, state.Checkpoint());
        state.SubStatus = WorkflowSubStatus.Suspended;
        Assert.Same(state, state.Checkpoint());
        state.SubStatus = WorkflowSubStatus.Finished;
        string json = JsonSerializer.Serialize(state.Checkpoint(), WorkflowDesign.Json);
        WorkflowState restored = JsonSerializer.Deserialize<WorkflowState>(
            json,
            WorkflowDesign.Json
        )!;
        Assert.Equal("pin", restored.DefinitionVersionId);
        Assert.Equal(7, restored.Revision);
        Assert.Equal(state.SubStatus, restored.SubStatus);
        Assert.Equal("terminal", restored.Output["operation"].ToString());
        Assert.Equal("winner", restored.Properties["Orux:Race:race"].GetString());
        Assert.Single(restored.Properties);
        Assert.Empty(restored.Slots);
        Assert.Empty(restored.Arrivals);
        Assert.Empty(restored.Shared);
        Assert.Single(state.Slots);
    }

    /// <summary>Checks that restoration preserves distinct operational cases.</summary>
    [Fact]
    public void RoundTripCheckpoint()
    {
        var state = new WorkflowState("version") { Revision = 1 };
        var cases = new OperationalValue<JsonElement>[] {
            new Successful<JsonElement>(JsonSerializer.SerializeToElement<object?>(null)),
            new OperationalCancelled("source", new("run", "visit")),
            new OperationalFailure("fault", "failure", new("run", "visit"))
        };
        foreach (OperationalValue<JsonElement> value in cases)
        {
            state.Slots["port"] = new MemoryBlock { Value = value };
            state.Slots["empty"] = new MemoryBlock();
            string json = JsonSerializer.Serialize(state, WorkflowDesign.Json);
            WorkflowState restored = JsonSerializer.Deserialize<WorkflowState>(
                json,
                WorkflowDesign.Json
            )!;
            Assert.Null(restored.Slots["empty"].Value);
            Assert.Equal(
                value.Value!.GetType(),
                restored.Slots["port"].Value!.Value.Value!.GetType()
            );
            Assert.Throws<JsonException>(
            () =>
                JsonSerializer.Deserialize<WorkflowState>(
                    json.Replace("\"case\"", "\"invalid\""),
                    WorkflowDesign.Json
                )
            );
        }
    }
}

/// <summary>Provides a typed activity fixture for module discovery.</summary>
[ActivityNamespace("MemoryProbe")]
[FlowNode("done")]
public sealed class MemorySchemaModule : ModuleActivity<int, bool>
{
    /// <inheritdoc />
    protected override ValueTask<(bool Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        int input
    ) =>
        ValueTask.FromResult((input > 0, "done"));
}
