using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.DocumentLibrary;

namespace Orux.Application.Ledger;

public sealed partial class MemoryRecallIndex
{
    /// <summary>Identifies procedure memory.</summary>
    public const string ProcedureMemory = "orux.procedure";
    /// <summary>Identifies memory cue.</summary>
    public const string MemoryCue = "orux.cue";

    // Only the explicit association phrases activate a cue. A word in the rationale,
    // expected result or contrary evidence must not accidentally activate the procedure.
    /// <summary>Returns the document definition for a cue.</summary>
    public static DocumentDefinition CueDefinition(string name)
    {
        var text = new { type = "string" };
        string[] required = ["scope", "cue", "associations"];
        if (name == ProcedureMemory)
            required = [.. required, "guidance", "expectation", "reconsiderWhen"];
        JsonElement schema = JsonSerializer.SerializeToElement(
            new
            {
                type = "object",
                properties = new
                {
                    scope = new { type = "string", maxLength = 128 },
                    cue = new { type = "string", maxLength = 256 },
                    associations = new
                    {
                        type = "array",
                        items = new { type = "string", maxLength = 96 },
                        maxItems = 16,
                    },
                    profile = new { type = "string", @enum = new[] { "host", "sandbox", "none" } },
                    guidance = text,
                    expectation = text,
                    reconsiderWhen = text,
                    dormant = new { type = "boolean" },
                },
                required,
                additionalProperties = false,
            });
        return new(name, 1, schema, new(["scope"], ["associations", "scope", "cue", "guidance"]));
    }

    internal static IEnumerable<string> Words(string value) =>
        DocumentWords().Matches(value).Select(m => m.Value.ToLowerInvariant());

    private static string[] AssociationPhrases(JsonElement payload)
    {
        string[] phrases = payload.GetProperty("associations").EnumerateArray()
            .Select(a => string.Join(' ', Words(a.GetString()!)))
            .Distinct(StringComparer.Ordinal).ToArray();
        if (phrases.Length == 0 || phrases.Any(p => p.Length == 0))
            throw new ApiError(422, "invalid_associations");
        foreach (JsonProperty field in payload.EnumerateObject())
            if (field.Value.ValueKind == JsonValueKind.String
                && string.IsNullOrWhiteSpace(field.Value.GetString()))
                throw new ApiError(422, "empty_memory_field");
        return phrases;
    }

    internal void PrepareLearningType(BrainReceipt item, Discovery change)
    {
        if (change.Name is not (ProcedureMemory or MemoryCue))
        {
            if (change.Definition is { } custom)
                Changes.LearnType(item.EventId, change, custom);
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
        Personal.EnsurePersonalType(item, change, definition);
    }

    // This index belongs to the learned revision. No second copy of the guidance is stored.
    internal void IndexAssociations(StoredDocument document)
    {
        foreach (DocumentLink link in document.Links)
            if (link.Kind is "supersedes" or "contradicts")
                writer.Document.MemoryChallenges.InsertIndexAssociations(link.Id, document.Id);
        if (document.Name is not (ProcedureMemory or MemoryCue))
            return;
        string[] phrases = AssociationPhrases(document.Payload);
        if (document.Payload.TryGetProperty("dormant", out JsonElement flag) && flag.GetBoolean())
            return;
        foreach (string phrase in phrases)
            writer.Document.MemoryTerms.InsertIndexAssociations(
                phrase.Split(' ')[0],
                phrase,
                document.Id);
    }
}
