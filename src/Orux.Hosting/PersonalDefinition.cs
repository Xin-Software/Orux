using System.Text.Json;

namespace Orux.Hosting;

internal sealed partial class DocumentRequests
{
    internal DocumentDefinition DefinePersonal(BrainReceipt item, string operation, string input)
    {
        if (input.Length > 16384)
            throw new ApiError(422, "invalid_learning");
        JsonElement request = JsonSerializer.Deserialize<JsonElement>(input);
        if (request.ValueKind != JsonValueKind.Object)
            throw new ApiError(422, "invalid_learning");
        CheckContent(request);
        DocumentDefinition definition = Definition(request);
        CheckType(definition.Name);
        return commands.Send<PersonalDefinitionCommand, DocumentDefinition>(
            new PersonalDefinitionCommand(item, "call:" + operation, definition)).Require();
    }

    private static void CheckType(string name)
    {
        if (name is PersonalLearning.FindingType or PersonalLearning.KnowledgeType
            or CueIndex.ProcedureMemory or CueIndex.MemoryCue)
            throw new ApiError(403, "protected_definition");
    }
}
