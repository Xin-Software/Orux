using Orux.Core;
using System.Text.Json;
using static Orux.Application.Ledger.MemoryRecallIndex;

namespace Orux.Application.Ledger;

internal sealed class LearningTypes(
    IDocumentStore documentData)
{
    internal void LearnType(string source, Discovery change, DocumentDefinition definition)
    {
        if (definition.Name != change.Name || definition.Version != change.Version)
            throw new ApiError(422, "definition_mismatch");
        if (definition.Version == 1)
        {
            documentData.AddType("local", definition);
            documentData.LearnType(definition.Name, source);
            return;
        }
        if (!documentData.HasName(definition.Name))
            throw new ApiError(403, "protected_definition");
        documentData.AddType("local", definition);
    }

    internal void PrepareLearningType(BrainReceipt item, Discovery change)
    {
        if (change.Name is not (ProcedureMemory or MemoryCue))
        {
            if (change.Definition is { } custom)
                LearnType(item.EventId, change, custom);
            return;
        }
        if (change.Version != 1 || change.Definition != null)
            throw new ApiError(422, "invalid_cue_definition");
        DocumentDefinition definition = CueDefinition(change.Name);
        try
        {
            definition.Compile().Validate(change.Payload);
        }
        catch (InvalidDataException)
        {
            throw new ApiError(422, "invalid_memory_payload");
        }
        EnsurePersonalType(item, change, definition);
    }

    internal void EnsureFindingType(BrainReceipt item, Discovery change)
    {
        var text = new { type = "string" };
        JsonElement schema = JsonSerializer.SerializeToElement(
            new
            {
                type = "object",
                properties = new { finding = text, scope = text, uncertainty = text },
                required = new[] { "finding", "scope", "uncertainty" },
            });
        var definition = new DocumentDefinition(
            change.Name,
            1,
            schema,
            new(["scope"], ["finding", "scope"]));
        EnsurePersonalType(item, change, definition);
    }

    internal void EnsurePersonalType(
        BrainReceipt item,
        Discovery change,
        DocumentDefinition definition)
    {
        // An earlier installation may already own this name. Never adopt a different schema.
        if (documentData.ReadEnsurePersonalType(change.Name) is not string prior)
            LearnType(item.EventId, change, definition);
        else if (prior != JsonSerializer.Serialize(definition))
            throw new ApiError(403, "protected_definition");
    }
}
