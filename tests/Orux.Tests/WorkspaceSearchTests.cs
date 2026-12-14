using System.Text.Json;
using Orux.Tools;
using Xunit;

namespace Orux.Tests;

/// <summary>Checks search semantics shared with the isolated workspace tools.</summary>
public sealed class WorkspaceSearchTests
{
    /// <summary>Search skips invalid UTF-8 and reports traversal limits.</summary>
    [Fact]
    public void ManagedSearchReportsIncompleteTraversal()
    {
        if (!OperatingSystem.IsLinux())
            return;
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            JsonElement Search() => JsonSerializer.SerializeToElement(
                WorkspaceFiles.Search(
                    root.FullName,
                    JsonSerializer.SerializeToElement(new { query = "hit" }),
                    default
                )
            );
            File.WriteAllBytes(Path.Combine(root.FullName, "bad"), [255, 104, 105, 116]);
            File.WriteAllText(Path.Combine(root.FullName, "good"), "hit");
            JsonElement result = Search();
            JsonElement match = Assert.Single(result.GetProperty("matches").EnumerateArray());
            Assert.Equal("good:1: hit", match.GetString());
            Assert.False(result.GetProperty("truncated").GetBoolean());
            for (int i = 0; i < 511; i++)
                File.WriteAllText(Path.Combine(root.FullName, $"entry{i}"), "");
            Assert.True(Search().GetProperty("truncated").GetBoolean());
        }
        finally
        {
            root.Delete(true);
        }
    }
}
