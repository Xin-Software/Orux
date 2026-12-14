using System.Text;
using System.Text.Json;
using Orux.Core;

namespace Orux.Tools;

/// <summary>Loads the active tool packages registered in local service state.</summary>
public static class ToolRegistry
{
    /// <summary>The maximum allowed number of active tools.</summary>
    public const int MaximumTools = 32;

    /// <summary>Returns the registered tools directory for the given state path.</summary>
    public static string DirectoryPath(string state) => Path.Combine(state, "registered-tools");

    /// <summary>Loads active tool packages and verifies their recorded revisions.</summary>
    public static IEnumerable<ToolPackage> Load(
        string state,
        ProtectedValues secrets,
        SandboxLimits? limits = null
    )
    {
        string directory = DirectoryPath(state);
        if (!Directory.Exists(directory))
            yield break;
        Skills.CheckPath(directory);
        var slot = new SemaphoreSlim(1, 1);
        string[] entries = Directory.EnumerateFiles(directory, "*.active")
            .Take(MaximumTools + 1).ToArray();
        if (entries.Length > MaximumTools)
            throw new InvalidDataException("Too many active tools.");
        foreach (string path in entries)
        {
            string revision = Encoding.ASCII.GetString(Skills.ReadFile(path, 64));
            if (revision.Length != 64 || !revision.All(char.IsAsciiHexDigitLower))
                throw new InvalidDataException("Invalid active tool revision.");
            byte[] bytes = Skills.ReadFile(Path.Combine(directory, revision + ".json"), 256 * 1024);
            ToolSnapshot snapshot = JsonSerializer.Deserialize<ToolSnapshot>(bytes)
                ?? throw new InvalidDataException("Missing tool snapshot.");
            var tool = new ToolPackage(snapshot, secrets, slot, state, limits);
            if (tool.Resource.Revision != revision ||
                tool.Resource.Id != Path.GetFileNameWithoutExtension(path))
                throw new InvalidDataException("Registered tool integrity check failed.");
            yield return tool;
        }
    }
}
