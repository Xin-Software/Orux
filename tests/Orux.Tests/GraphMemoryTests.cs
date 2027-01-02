using Orux.Domain;
using Xunit;

namespace Orux.Tests;

/// <summary>Checks graph invariants independently of the inference provider.</summary>
public sealed class GraphMemoryTests
{
    private static readonly MemoryBody Body = new("title", "description", "content");

    /// <summary>Requires a complete, distinct explanation for each destination.</summary>
    [Fact]
    public void DescribedLinks()
    {
        var arc = new MemoryArc("b", "Earlier deployment");
        Assert.True((Body with { Links = [arc] }).Valid("a"));
        Assert.False((Body with { Links = [arc, arc] }).Valid("a"));
        Assert.False((Body with { Links = [arc] }).Valid("b"));
        Assert.False((Body with { Links = [new("b", "")] }).Valid("a"));
        Assert.False((Body with { Content = " " }).Valid("a"));
        Assert.False((Body with { Content = "invalid\0content" }).Valid("a"));
    }

    /// <summary>Both writers accept the same metadata and preserve long content.</summary>
    [Fact]
    public void SharedContentRules()
    {
        string title = string.Concat(Enumerable.Repeat("🌳", 160));
        string description = new('d', 512);
        string message = title + new string('a', 20000);
        string reply = description + "more";
        MemoryBody captured = MemoryBody.FromExchange(message, reply, "[]");
        var authored = new MemoryBody(title, description, $"{message}\n{reply}\n[]");
        Assert.Equal(authored, captured);
        Assert.True(captured.Valid("m1"));
        Assert.True(authored.Valid("m2"));
        Assert.False((authored with { Title = title + "x" }).Valid("m2"));
        Assert.False((authored with { Description = description + "x" }).Valid("m2"));
    }

    /// <summary>Consultation is distinct from evidence and semantic association.</summary>
    [Theory]
    [InlineData("a", "b", "consultation", true)]
    [InlineData("a", "b", "provenance", true)]
    [InlineData("a", "b", "semantic", true)]
    [InlineData("a", "a", "semantic", false)]
    [InlineData("a", "b", "unknown", false)]
    public void Relationship(string source, string target, string kind, bool valid)
    {
        var edge = new MemoryRelationship(source, target, kind, "related");
        Assert.Equal(valid, edge.Valid());
        Assert.False((edge with { Label = " " }).Valid());
    }

    /// <summary>Revisions, protection and age independently prevent replacement.</summary>
    [Fact]
    public void Retention()
    {
        const long week = 7 * 86400;
        var node = new GraphMemory("a", 2, 0, 70, false, [1], Body);
        GraphMemory original = node with { Id = "m1", Revision = 1 };
        Assert.False(original.Editable(1));
        Assert.False(original.Replaceable("b", 1, week + 70));
        Assert.True(node.Replaceable("b", 2, week + 70));
        Assert.False(node.Replaceable("b", 2, week + 69));
        Assert.False(node.Replaceable("b", 1, week + 70));
        Assert.False(node.Replaceable("a", 2, week + 70));
        Assert.False((node with { Protected = true }).Replaceable("b", 2, week + 70));
        Assert.False(GraphMemory.Expired(0, week, 30 * 86400 - 1));
        Assert.True(GraphMemory.Expired(0, week, 30 * 86400));
        Assert.False(GraphMemory.Expired(0, 29 * 86400, 30 * 86400));
    }
}
