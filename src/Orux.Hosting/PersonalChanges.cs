using System.Text.Json;

namespace Orux.Hosting;

internal sealed partial class DocumentRequests
{
    private sealed record Interpretation(
        string Finding,
        string Scope,
        string Uncertainty,
        string[]? Sources = null,
        string? Id = null,
        long ExpectedRevision = 0,
        DocumentLink[]? Links = null);

    internal object PersonalChange(
        BrainReceipt item,
        string operation,
        string method,
        string input)
    {
        if (input.Length > 16384)
            throw new ApiError(422, "invalid_learning");
        JsonElement request = JsonSerializer.Deserialize<JsonElement>(input);
        if (request.ValueKind != JsonValueKind.Object)
            throw new ApiError(422, "invalid_learning");
        CheckContent(request);
        string receipt = "call:" + operation;
        if (method == "define")
        {
            DocumentDefinition definition = Definition(request);
            CheckType(definition.Name);
            return commands.Send<PersonalDefinitionCommand, DocumentDefinition>(
                new PersonalDefinitionCommand(item, receipt, definition)).Require();
        }
        Discovery change;
        try
        {
            change = ParseChange(request, method);
        }
        catch (JsonException)
        {
            // A malformed proposal is correctable. Never reinterpret a storage failure.
            throw new ApiError(422, "invalid_learning_shape");
        }
        try
        {
            return commands.Send<PersonalChangeCommand, object>(
                new PersonalChangeCommand(item, receipt, change, embeddings.Model)).Require();
        }
        catch (ApiError e) when (e.Message == "document_conflict" && change.Id != null)
        {
            return commands.Send<LearningConflictCommand, object>(
                new LearningConflictCommand(item, change.Id)).Require();
        }
    }

    private static void CheckType(string name)
    {
        if (DiscoveryEvents.LocalIndex && name == PersonalLearning.OverviewType)
            throw new ApiError(403, "protected_definition");
        if (name is PersonalLearning.FindingType or PersonalLearning.KnowledgeType
            or CueIndex.ProcedureMemory or CueIndex.MemoryCue)
            throw new ApiError(403, "protected_definition");
    }

    private static Discovery ParseDocument(JsonElement request)
    {
        Discovery custom = request.Deserialize<Discovery>(Options)!;
        if (custom.Name is not (CueIndex.ProcedureMemory or CueIndex.MemoryCue)
            && (!DiscoveryEvents.LocalIndex || custom.Name != PersonalLearning.OverviewType))
            CheckType(custom.Name);
        if (custom.Definition != null)
            throw new ApiError(422, "define_separately");
        return custom;
    }

    private static Discovery ParseChange(JsonElement request, string method)
    {
        if (method == "encode" && request.TryGetProperty("payload", out _))
            return ParseDocument(request);
        Interpretation value = request.Deserialize<Interpretation>(Options)!;
        if (method == "remember" && (value.Id != null || value.ExpectedRevision != 0))
            throw new ApiError(422, "invalid_discovery");
        if (string.IsNullOrWhiteSpace(value.Finding)
            || string.IsNullOrWhiteSpace(value.Scope)
            || string.IsNullOrWhiteSpace(value.Uncertainty))
            throw new ApiError(422, "empty_finding");
        JsonElement payload = JsonSerializer.SerializeToElement(
            new { finding = value.Finding, scope = value.Scope, uncertainty = value.Uncertainty });
        return new(
            method == "remember" ? PersonalLearning.FindingType : PersonalLearning.KnowledgeType,
            1,
            payload,
            Id: value.Id,
            ExpectedRevision: value.ExpectedRevision,
            Links: value.Links,
            Sources: method == "remember" && value.Sources is { Length: 0 } ? null : value.Sources);
    }
}
