using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orux.Application.Resources;

/// <summary>Defines a schema that workflows can reference by name.</summary>
/// <param name="Id">The type identifier.</param>
/// <param name="Description">The type description.</param>
/// <param name="Schema">The schema for values of this type.</param>
public sealed record NamedType(string Id, string Description, JsonElement Schema);

/// <summary>Defines one revision of a named schema.</summary>
/// <param name="Id">The type identifier.</param>
/// <param name="Description">The type description for this revision.</param>
/// <param name="Schema">The schema for values of this revision.</param>
/// <param name="Revision">The type revision number.</param>
/// <param name="Retired">Whether this revision has been retired.</param>
/// <param name="Dependencies">The pinned global type references used by this revision.</param>
public sealed record TypeRevision(
    string Id,
    string Description,
    JsonElement Schema,
    int Revision,
    bool Retired,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string[]? Dependencies = null);

/// <summary>Resolves named schema references for workflow contracts.</summary>
public static class NamedTypes
{
    /// <summary>Collects the pinned global type references used by the schemas.</summary>
    public static string[] Dependencies(
        IReadOnlyList<TypeRevision> revisions,
        IEnumerable<JsonElement> schemas)
    {
        SortedSet<string> pins = new(StringComparer.Ordinal);
        void Visit(JsonElement schema)
        {
            if (schema.ValueKind != JsonValueKind.Object)
                return;

            PinGlobal(schema, revisions, pins);
            if (schema.TryGetProperty("properties", out JsonElement fields)
                && fields.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty field in fields.EnumerateObject())
                    Visit(field.Value);
            if (schema.TryGetProperty("items", out JsonElement item))
                Visit(item);
        }
        foreach (JsonElement schema in schemas)
            Visit(schema);
        return pins.ToArray();
    }

    private static void PinGlobal(
        JsonElement schema,
        IReadOnlyList<TypeRevision> revisions,
        SortedSet<string> pins)
    {
        if (schema.TryGetProperty("$ref", out JsonElement reference)
            && reference.ValueKind == JsonValueKind.String
            && reference.GetString() is { } key
            && key.StartsWith("global:", StringComparison.Ordinal))
        {
            TypeRevision? resolved = revisions
                .Where(t => key == $"global:{t.Id}@{t.Revision}" || key == "global:" + t.Id)
                .MaxBy(t => t.Revision);
            if (resolved == null)
                throw new InvalidDataException("Unresolved global type reference.");
            pins.Add($"global:{resolved.Id}@{resolved.Revision}");
            pins.UnionWith(resolved.Dependencies ?? []);
        }
    }

    /// <summary>Indexes global revisions and local definitions by schema reference.</summary>
    public static Dictionary<string, JsonElement> Definitions(
        IEnumerable<TypeRevision> revisions,
        Dictionary<string, JsonElement>? local = null)
    {
        Dictionary<string, JsonElement> definitions = new(StringComparer.Ordinal);
        foreach (IGrouping<string, TypeRevision> group in revisions.GroupBy(t => t.Id))
        {
            foreach (TypeRevision type in group)
                definitions.Add($"global:{type.Id}@{type.Revision}", type.Schema);
            TypeRevision latest = group.MaxBy(t => t.Revision)!;
            if (!latest.Retired)
                definitions.Add($"global:{latest.Id}", latest.Schema);
        }
        if (local?.Count > 32)
            throw new InvalidDataException("Local type limit exceeded.");
        foreach ((string? name, JsonElement schema) in local ?? [])
        {
            if (!WorkflowDesign.Identifier(name))
                throw new InvalidDataException("Invalid local type identifier.");
            definitions.Add("local:" + name, schema);
        }
        return definitions;
    }
}
