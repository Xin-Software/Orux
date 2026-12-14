using System.Text.Json;
using Orux.Core;
using Xunit;

namespace Orux.Tests;

/// <summary>Checks the delegation contract for child sessions.</summary>
public class DelegationTests
{
    private static readonly CallValue Input = new(
        "schema",
        Contract: JsonSerializer.SerializeToElement(new { type = "string" })
    );

    /// <summary>Checks that the model receives only the selected fields.</summary>
    [Theory]
    [InlineData("Managed Agent")]
    [InlineData("Custom Agent")]
    [InlineData("Intelligent Dispatch")]
    public void OnlyAuthorSelectedFieldsReachTheModel(string kind)
    {
        var catalog = new Catalog();
        catalog.AddResource(new("environment", "dev", 1, "rev", ""));
        var child = new ChildSession(
            "",
            ReadOnly: true,
            Select: ["name", "directory", "environment"],
            Environments: ["dev"]
        );
        var row = new WorkflowRow(
            "delegate",
            "Delegate",
            kind,
            "",
            [],
            ChildSessions: new() { ["worker"] = child }
        );
        Assert.True(child.Valid(row, null, catalog));
        Assert.False(child.Valid(row with { Kind = "Call workflow" }, null, catalog));
        JsonElement properties = row.CallableParameters("worker", Input).GetProperty("properties");
        Assert.False(properties.TryGetProperty("readOnly", out _));
        Assert.Equal(
            "dev",
            properties.GetProperty("environment").GetProperty("enum")[0].GetString()
        );
        JsonElement args = JsonSerializer.SerializeToElement(
            new
            {
                name = "one",
                directory = "first",
                environment = "dev",
                arguments = new { input = "task" },
            }
        );
        ChildSession chosen = child.Resolve(row.SeparateDelegation("worker", ref args));
        Assert.Equal("one", chosen.Name);
        Assert.True(chosen.ReadOnly);
        Assert.Equal("\"task\"", Input.ToolInput(args));
        Assert.Throws<InvalidDataException>(
            () =>
            child.Resolve(
                JsonSerializer.SerializeToElement(
                    new
                    {
                        name = "two",
                        directory = "second",
                        environment = "other",
                    }
                )
            )
        );
        Assert.Throws<InvalidDataException>(
            () =>
            child.Resolve(
                JsonSerializer.SerializeToElement(
                    new
                    {
                        name = "two",
                        directory = "second",
                        environment = "dev",
                        readOnly = false,
                    }
                )
            )
        );
    }

    /// <summary>Checks the path constraints for shared directories.</summary>
    [Theory]
    [InlineData("../private")]
    [InlineData("a/../b")]
    [InlineData("a/./b")]
    [InlineData("/absolute")]
    [InlineData("C:/drive")]
    [InlineData("path\\file")]
    [InlineData("trailing.")]
    public void SharedDirectoriesRequireRelativeComponents(string location) =>
        Assert.False(EnvironmentPolicy.ValidLocation(location));
}
