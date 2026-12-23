using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.AI;
using Xunit;

namespace Orux.Tests;

/// <summary>Checks the provider projection independently of provider cache availability.</summary>
public sealed class CacheBoundaryTests
{
    private static byte[] Request(string instruction, string evidence) =>
        JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                tools = new[] { new { type = "function", function = new { name = "lookup" } } },
                messages = new object[]
                {
                    new { role = "system", content = "Identity" },
                    new { role = "developer", content = instruction },
                    new { role = "user", content = "Check the decision" },
                    new { role = "assistant", tool_calls = new[] { new { id = "call" } } },
                    new { role = "tool", tool_call_id = "call", content = evidence },
                },
            }
        );

    /// <summary>Verifies that the rolling tool result does not change earlier boundaries.</summary>
    [Fact]
    public void StableBoundariesPreserveContent()
    {
        byte[] bytes = Request("Read only", "Old decision");
        JsonNode original = JsonNode.Parse(bytes)!;
        JsonNode marked = JsonNode.Parse(OpenAIBreakpoints.Mark(bytes, 4096)!)!;
        JsonNode revised = JsonNode.Parse(
            OpenAIBreakpoints.Mark(Request("Read only", "Correction"), 4096)!
        )!;
        Assert.Equal(original["tools"]!.ToJsonString(), marked["tools"]!.ToJsonString());
        JsonArray messages = marked["messages"]!.AsArray();
        for (int i = 0; i < 4; i++)
            Assert.True(JsonNode.DeepEquals(messages[i], revised["messages"]![i]));
        Assert.DoesNotContain("Old decision", revised.ToJsonString());
        foreach (int index in new[] { 1, 2 })
        {
            JsonNode part = Assert.Single(messages[index]!["content"]!.AsArray())!;
            Assert.Equal("explicit", (string?)part["prompt_cache_breakpoint"]!["mode"]);
            messages[index]!["content"] = part["text"]!.DeepClone();
        }
        Assert.True(JsonNode.DeepEquals(original, marked));
    }

    /// <summary>Falls back to the original payload when a marker exceeds capacity.</summary>
    [Fact]
    public void BoundariesRespectWireCapacity()
    {
        byte[] bytes = Request("Instructions", "Result");
        Assert.Null(OpenAIBreakpoints.Mark(bytes, bytes.Length + 1));
        Assert.Null(OpenAIBreakpoints.Mark("""{"messages":[]}"""u8.ToArray(), 4096));
    }
}
