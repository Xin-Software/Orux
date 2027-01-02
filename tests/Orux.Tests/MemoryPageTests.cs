using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Application;
using Orux.Domain;
using Xunit;

namespace Orux.Tests;

/// <summary>Verifies byte limits and revision ownership of memory continuations.</summary>
public sealed class MemoryPageTests
{
    private static GraphMemory Memory(string id, string content) =>
        new(id, 1, 0, 0, false, [1], new("title", "description", content));

    private static object Describe(GraphMemory node) =>
        new { node.Id, node.Revision, links = Array.Empty<object>() };

    private static int Size(MemoryPages pages) =>
        Capacity.SerializedSize(JsonSerializer.Serialize(pages, JsonSerializerOptions.Web));

    /// <summary>Escaped JSON, newlines and non-BMP text must survive every page boundary.</summary>
    [Theory]
    [InlineData("m1", 1024)]
    [InlineData("summary", 2049)]
    [InlineData("m17/c2", 1024)]
    public void LosslessPages(string id, int budget)
    {
        string content = string.Concat(Enumerable.Repeat("A🌎漢\n\"\\&", 500));
        GraphMemory[] nodes = [Memory(id, content)];
        var actual = new StringBuilder();
        string? cursor = null;
        do
        {
            MemoryPages result = MemoryPages.Build(nodes, cursor, Describe, budget);
            Assert.InRange(Size(result), 1, budget);
            MemoryRange range = Assert.Single(result.Ranges(nodes, cursor));
            Assert.Equal(actual.Length, range.Start);
            Assert.False(range.Start == 0 && range.End == range.Length);
            JsonObject doc = Assert.Single(result.Documents);
            string part = doc["content"]!.GetValue<string>();
            Assert.NotEmpty(part);
            actual.Append(part);
            Assert.True(actual.Length <= content.Length);
            cursor = doc["nextCursor"]?.GetValue<string>();
        }
        while (cursor != null);
        Assert.Equal(content, actual.ToString());
    }

    /// <summary>Small documents get full reads while the large one continues separately.</summary>
    [Fact]
    public void Batch()
    {
        GraphMemory[] nodes =
        [
            Memory("m1", new string('x', 9000)),
            Memory("m2", "small"),
            Memory("m3", "third"),
            Memory("m4", "fourth"),
        ];
        MemoryPages result = MemoryPages.Build(nodes, null, Describe, 2048);
        Assert.True(Size(result) <= 2048);
        Assert.Equal(
            nodes[1..].Select(n => n.Id),
            result.Ranges(nodes, null).Where(p => p.Start == 0 && p.End == p.Length)
                .Select(p => p.Id));
        string cursor = result.Documents[0]["nextCursor"]!.GetValue<string>();
        Assert.Throws<ApiError>(() => MemoryPages.Build(nodes, cursor, Describe, 2048));
        Assert.Throws<ApiError>(() => MemoryPages.Build([nodes[1]], cursor, Describe, 2048));
        GraphMemory revised = nodes[0] with { Revision = 2 };
        Assert.Throws<ApiError>(() => MemoryPages.Build([revised], cursor, Describe, 2048));
        MemoryPages next = MemoryPages.Build([nodes[0]], cursor, Describe, 16384);
        Assert.Null(next.Documents[0]["nextCursor"]);
        Assert.True(Assert.Single(next.Ranges([nodes[0]], cursor)).Start > 0);
        Assert.Equal(
            nodes[0].Body.Content,
            (string?)result.Documents[0]["content"] + (string?)next.Documents[0]["content"]);
    }

    /// <summary>Links cannot displace content or exceed the workflow budget.</summary>
    [Fact]
    public void Links()
    {
        GraphMemory[] nodes = [Memory("m1", "original")];
        object DescribeLinks(GraphMemory node) => new
        {
            node.Id,
            links = Enumerable.Range(0, 64).Select(i => new { id = $"m{i + 2}", title = "樹" }),
        };
        MemoryPages result = MemoryPages.Build(nodes, null, DescribeLinks, 1024);
        JsonObject doc = Assert.Single(result.Documents);
        Assert.InRange(doc["links"]!.AsArray().Count, 1, 63);
        Assert.True((bool)doc["linksTruncated"]!);
        Assert.Null(doc["nextCursor"]);
        Assert.True(Size(result) <= 1024);
    }
}
