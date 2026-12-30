using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orux.Application.Workflows;

/// <summary>Describes a workflow activity available for authoring and execution.</summary>
/// <param name="Kind">The activity kind.</param>
/// <param name="Fields">The names of the activity fields.</param>
/// <param name="Exits">The declared outcome names.</param>
/// <param name="Inputs">The input port names.</param>
/// <param name="Outputs">The output port names.</param>
/// <param name="Human">Whether the activity requires human interaction.</param>
/// <param name="DynamicExits">Whether the activity can derive its outcomes.</param>
/// <param name="Configuration">The configuration fields, if any.</param>
/// <param name="Version">The descriptor version.</param>
/// <param name="GrantType">The type of resource grant required by the activity.</param>
/// <param name="GrantId">The identifier of the resource grant required by the activity.</param>
/// <param name="NativeType">The underlying workflow activity type, if recorded.</param>
/// <param name="InputSchema">The optional input schema.</param>
/// <param name="OutputSchema">The optional output schema.</param>
public sealed record BlockDescriptor(
    string Kind,
    string[] Fields,
    string[] Exits,
    string[] Inputs,
    string[] Outputs,
    bool Human = false,
    bool DynamicExits = false,
    ActivityField[]? Configuration = null,
    int Version = 1,
    string? GrantType = null,
    string? GrantId = null,
    string? NativeType = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    JsonElement? InputSchema = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    JsonElement? OutputSchema = null)
{
    // Only modules that support isolated activations may run in a shared coordinator.
    /// <summary>Indicates whether supports isolation applies.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool SupportsIsolation { get; init; }

    /// <summary>Returns the activity descriptors registered in the catalog.</summary>
    public static IEnumerable<BlockDescriptor> Available(Catalog catalog) =>
        catalog.Activities.Values;
}

/// <summary>Defines the value and limits for an activity configuration field.</summary>
/// <param name="Name">The configuration field name.</param>
/// <param name="Type">The field value type.</param>
/// <param name="Default">The default value for the field.</param>
/// <param name="Minimum">The minimum numeric value or string length.</param>
/// <param name="Maximum">The maximum numeric value or string length.</param>
/// <param name="ResourceType">The resource type referenced by the field, if any.</param>
public sealed record ActivityField(
    string Name,
    string Type,
    JsonElement Default,
    int? Minimum = null,
    int? Maximum = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? ResourceType = null)
{
    // New optional settings must not change the native encoding of existing revisions.
    /// <summary>Indicates whether omit when unset applies.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool OmitWhenUnset { get; init; }

    /// <summary>Checks membership in the selection.</summary>
    public bool Included(WorkflowRow row) =>
        !OmitWhenUnset || row.Configuration?.ContainsKey(Name) == true;

    /// <summary>Checks whether a JSON value matches the field type and its limits.</summary>
    public bool Accepts(JsonElement value) => Type switch
    {
        "Int32" => value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out int n) && n >= Minimum && n <= Maximum,
        "Boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "String" => value.ValueKind == JsonValueKind.String
            && value.GetString()!.Length >= Minimum && value.GetString()!.Length <= Maximum,
        _ => false
    };
}
