using System.Text.Json;
using System.Text.Json.Nodes;
using Elsa.Workflows;
using Elsa.Extensions;
using Orux.Core;

namespace Orux.Workflows;

// Uses the owning native execution context and the native commit lifecycle. There
// is no external store, commit policy, or second mutable working-value dictionary.
/// <summary>Persists typed operational values with the native workflow execution commit.</summary>
public sealed class OperationalStorageDriver : IStorageDriver
{
    internal const string Tag = "orux-operational";
    private static VariablesDictionary Entries(StorageDriverContext context) =>
        context.ExecutionContext.Properties.GetOrAdd(
            WorkflowInstanceStorageDriver.VariablesDictionaryStateKey,
            () => new VariablesDictionary()
        );
    /// <summary>Gets the priority used to select this storage driver.</summary>
    public double Priority => 0;
    /// <summary>Gets the storage tag used for operational values.</summary>
    public IEnumerable<string> Tags => [Tag];

    /// <summary>Serializes and stores the operational value for the slot.</summary>
    public ValueTask WriteAsync(string id, object value, StorageDriverContext context)
    {
        if (value is not OperationalValue<JsonElement> operation)
            throw new InvalidDataException("Invalid native operational slot type.");
        // Serialize before replacing the persisted entry. Exceptions must abort the
        // native commit, never leave a stale entry and report a successful save.
        JsonNode? json = JsonSerializer.SerializeToNode(operation, WorkflowDesign.Json);
        Entries(context)[id] = json!;
        return ValueTask.CompletedTask;
    }

    /// <summary>Reads an operational value or the slot’s explicit absence marker.</summary>
    public ValueTask<object?> ReadAsync(string id, StorageDriverContext context)
    {
        if (!Entries(context).TryGetValue(id, out JsonNode? node))
            throw new InvalidDataException("Missing persisted native operational slot.");
        // Present null denotes an absent slot. A successful null has a union envelope.
        object? value = node == null
            ? (object?)null
            : node.Deserialize<OperationalValue<JsonElement>>(WorkflowDesign.Json);
        return new(value);
    }

    /// <summary>Marks the operational slot as absent.</summary>
    public ValueTask DeleteAsync(string id, StorageDriverContext context)
    {
        // Elsa also calls Delete for uninitialised values during SaveVariables.
        // Keep an explicit absence marker so a lost entry cannot become absence.
        Entries(context)[id] = null!;
        return ValueTask.CompletedTask;
    }
}
