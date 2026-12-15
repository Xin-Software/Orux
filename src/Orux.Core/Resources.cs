using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Orux.Core;

internal interface IProviderLifecycle
{
    void Refresh();
    IDisposable BeginPublication();
}

/// <summary>Describes a revision of a resource available for workflow operations.</summary>
/// <param name="Type">The resource kind.</param>
/// <param name="Id">The resource identifier.</param>
/// <param name="SchemaVersion">The version of the resource metadata schema.</param>
/// <param name="Revision">The identifier of this resource revision.</param>
/// <param name="Description">The description supplied by the resource provider.</param>
public sealed record Resource(
    string Type,
    string Id,
    int SchemaVersion,
    string Revision,
    string Description
)
{
    /// <summary>The optional capabilities advertised by the resource provider.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? Capabilities { get; init; }
}

/// <summary>Supplies metadata for a set of resources.</summary>
public interface IResourceProvider
{
    /// <summary>The resources currently supplied by this provider.</summary>
    IEnumerable<Resource> Metadata { get; }
}

/// <summary>Provides the skills loaded from the configured directory at startup.</summary>
public sealed partial class Skills : IResourceProvider
{
    private readonly Dictionary<string, (Resource Resource, string Content)> entries =
        new(StringComparer.Ordinal);

    /// <summary>Snapshots the skill files explicitly configured by the administrator.</summary>
    public Skills(string? directory)
    {
        if (directory == null)
            return;

        string root = Path.GetFullPath(directory);
        CheckPath(root);
        foreach (string path in Directory.EnumerateDirectories(root).Take(65))
        {
            if (entries.Count == 64)
                throw new InvalidDataException("Skill count exceeds 64");

            string file = Path.Combine(path, "SKILL.md");
            byte[] bytes = ReadFile(file, 16384);
            string text = new UTF8Encoding(false, true).GetString(bytes).Replace("\r\n", "\n");
            Match header = Header().Match(text);
            if (!header.Success || header.Groups[1].Value != Path.GetFileName(path))
                throw new InvalidDataException("Unsupported skill front matter or mismatched name");

            string id = header.Groups[1].Value;
            var resource = new Resource(
                "skill",
                id,
                1,
                Convert.ToHexStringLower(SHA256.HashData(bytes)),
                header.Groups[2].Value
            );
            entries.Add(id, (resource, text[header.Length..]));
        }
    }

    /// <summary>Returns the available skills in identifier order.</summary>
    public IEnumerable<Resource> Metadata =>
        entries.Values.Select(entry => entry.Resource).OrderBy(r => r.Id);

    /// <summary>Looks up a skill's metadata and content by its identifier.</summary>
    public (Resource Resource, string Content) Read(string id) =>
        entries.TryGetValue(id, out (Resource Resource, string Content) entry)
            ? entry
            : throw new ApiError(404, "unknown_skill");

    internal static void CheckPath(string path)
    {
        for (string? current = Path.GetFullPath(path);
            current != null;
            current = Path.GetDirectoryName(current))
        {
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Symlinked configuration paths are unsupported");
        }
    }

    /// <summary>Reads a size-bounded configuration file from a path without symlinks.</summary>
    public static byte[] ReadFile(string path, int maximum)
    {
        CheckPath(path);
        using FileStream file = File.OpenRead(path);
        if (!file.CanSeek || file.Length > maximum)
            throw new InvalidDataException("Configuration file exceeds size limit");

        byte[] bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        if (file.ReadByte() != -1)
            throw new InvalidDataException("Configuration changed while reading");
        return bytes;
    }

    [GeneratedRegex(
        @"\A---\nname: ([a-z0-9][a-z0-9-]{0,63})\ndescription: ([^\r\n]{1,256})\n---\n",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex Header();
}

/// <summary>Discovers the models available on a provider connection.</summary>
public interface IModelDiscovery
{
    /// <summary>Lists the models, optionally refreshing the discovery results.</summary>
    Task<object> List(string connection, bool refresh, CancellationToken cancellation);
}
