using System.Text.Json;

namespace Orux.Application.Resources;

/// <summary>A portable skill supplied as data to a model activity.</summary>
/// <param name="Name">The unique skill identifier.</param>
/// <param name="Description">The summary shown before loading.</param>
/// <param name="Instructions">The full guidance.</param>
public sealed record SkillDefinition(string Name, string Description, string Instructions)
{
    /// <summary>Gets the schema for one direct skill.</summary>
    public static JsonElement Schema { get; } = JsonSerializer.Deserialize<JsonElement>(
        """
        {"type":"object","properties":{
          "name":{"type":"string","maxLength":64},
          "description":{"type":"string","maxLength":1024},
          "instructions":{"type":"string"}
        },"required":["name","description","instructions"],"additionalProperties":false}
        """);

    /// <summary>Gets the schema for a skill collection.</summary>
    public static JsonElement Collection { get; } =
        JsonSerializer.SerializeToElement(new { type = "array", items = Schema, maxItems = 64 });
}

/// <summary>Reads bounded text inside the effective session directory.</summary>
public interface IEnvironmentFiles
{
    /// <summary>Reads matching files or inherited guidance for a null pattern.</summary>
    Task<Dictionary<string, string>> Read(
        IToolOperations ledger,
        string run,
        string? pattern,
        bool headers,
        CancellationToken cancellation);
}
