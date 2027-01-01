using System.Text.Json;
using Orux.Domain;
using Xunit;

namespace Orux.Tests;

/// <summary>Checks transcript admission and recursive evidence addressing.</summary>
public class ExperienceTests
{
    private static Experience Turn(int index) => new(
        index,
        $"event-{index}",
        $"run-{index}",
        $"message-{index}",
        "reply",
        JsonSerializer.Deserialize<object[]>("""[{"name":"shell","result":"answer"}]""")!);

    /// <summary>Retains complete recent evidence, even after the sixth turn.</summary>
    [Fact]
    public void WholeExchanges()
    {
        Experience[] all = Enumerable.Range(1, 12).Select(Turn).ToArray();
        static int Size(Experience t) => JsonSerializer.SerializeToUtf8Bytes(t).Length;

        Assert.Equal(all, Experience.Retain(all, 8192, Size));
        Assert.Empty(Experience.Retain(all, 1, Size));
        Experience[] suffix = Experience.Retain(all, 512, Size);
        Assert.NotEmpty(suffix);
        Assert.Equal(all[^suffix.Length..], suffix);
        Assert.Contains("answer", JsonSerializer.Serialize(suffix[^1].Tools));
    }

    /// <summary>Preserves stable addresses through intermediate summaries.</summary>
    [Fact]
    public void RangeReferences()
    {
        Experience[] all = Enumerable.Range(1, 8).Select(Turn).ToArray();
        string json = JsonSerializer.Serialize(Experience.Children(all));
        Assert.Contains("experience:1:4", json);
        Assert.Contains("experience:5:8", json);
        Assert.Equal(4, Experience.Children(all[..4]).Length);
    }
}
