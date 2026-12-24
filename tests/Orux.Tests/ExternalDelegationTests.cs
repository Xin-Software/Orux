using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Orux.Core;
using Orux.Hosting;
using Xunit;

namespace Orux.Tests;

/// <summary>Checks construction of the external delegation contract.</summary>
public sealed class ExternalDelegationTests
{
    private static readonly IConfiguration Config = new ConfigurationBuilder().Build();
    private static readonly string Oversized = new('a', 129);

    /// <summary>Rejects blank or oversized input-state names.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("oversized")]
    public void RejectsInvalidInputState(string inputState)
    {
        InvalidDataException error = Reject(
            Contract(inputState: Name(inputState), respond: "/tasks/{id}/respond")
        );
        Assert.Equal("Invalid human checkpoint mapping", error.Message);
    }

    /// <summary>Rejects blank or oversized human-only state names.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("oversized")]
    public void RejectsInvalidHumanOnlyState(string humanOnlyState)
    {
        InvalidDataException error = Reject(Contract(humanOnlyState: Name(humanOnlyState)));
        Assert.Equal("Invalid human checkpoint mapping", error.Message);
    }

    /// <summary>Rejects blank or oversized checkpoint field names.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("oversized")]
    public void RejectsInvalidCheckpointField(string checkpointField)
    {
        InvalidDataException error = Reject(
            Contract(humanOnlyState: "waiting", checkpointField: Name(checkpointField))
        );
        Assert.Equal("Invalid human checkpoint mapping", error.Message);
    }

    /// <summary>Accepts a contract that maps human checkpoints.</summary>
    [Fact]
    public void AcceptsValidCheckpointContract()
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            using var delegation = new Delegation(
                Write(root, Contract()),
                new ProtectedValues(),
                Config
            );
            Assert.Equal(64, delegation.Revision.Length);
        }
        finally
        {
            root.Delete(true);
        }
    }

    private static string Name(string value) => value == "oversized" ? Oversized : value;

    private static object Contract(
        string? inputState = "needsInput",
        string? humanOnlyState = "waiting",
        string? checkpointField = "checkpoint",
        string? respond = "/tasks/{id}/respond"
    ) => new
    {
        origin = "http://127.0.0.1:8089",
        create = "/tasks",
        status = "/tasks/{id}",
        result = "/tasks/{id}/result",
        idField = "id",
        stateField = "state",
        resultField = "result",
        completeState = "done",
        failedState = "failed",
        humanOnlyState,
        checkpointField,
        inputState,
        respond
    };

    private static InvalidDataException Reject(object contract)
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            string path = Write(root, contract);
            return Assert.Throws<InvalidDataException>(
                () => new Delegation(path, new ProtectedValues(), Config)
            );
        }
        finally
        {
            root.Delete(true);
        }
    }

    private static string Write(DirectoryInfo root, object contract)
    {
        string path = Path.Combine(root.FullName, "endpoint.json");
        File.WriteAllText(path, JsonSerializer.Serialize(contract));
        return path;
    }
}
