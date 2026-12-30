using Orux.Application.Resources;
using Orux.Application.Workflows;
using System.Text.Json;
using static Orux.Application.Workflows.WorkflowDesign;
using static Orux.Workflows.WorkflowDefinitionFiles;

namespace Orux.Workflows;

internal sealed record WorkflowRevision(WorkflowDesign Design, string ExecutionHash)
{
    internal static string Create(WorkflowDesign draft, Catalog catalog)
    {
        WorkflowDesign pinned = draft.PinTypes(catalog);
        string native = pinned.Native(catalog);
        if (System.Text.Encoding.UTF8.GetByteCount(native) > DefinitionBytes)
            throw new ApiError(422, "definition_too_large");
        return JsonSerializer.Serialize(new WorkflowRevision(pinned, Hash(native)), Json);
    }

    internal static WorkflowRevision Read(string body) =>
        JsonSerializer.Deserialize<WorkflowRevision>(body, Json)
        ?? throw new InvalidDataException("Missing workflow revision.");

    internal string Compile(Catalog catalog)
    {
        Design.ValidatePins(catalog);
        string native = Design.Native(catalog);
        Verify(native);
        return native;
    }

    internal void Verify(string native)
    {
        if (Hash(native) != ExecutionHash)
            throw new InvalidDataException("Compiled workflow differs from the pinned revision.");
    }
}

internal static class WorkflowCompiler
{
    internal static string Render(System.Text.Json.Nodes.JsonNode design) =>
        design.ToJsonString(Json);

    internal static string Native(this WorkflowDesign pinned, Catalog catalog)
    {
        if (!pinned.UsesExplicitScheduling || pinned.Data?.Version != 2
            || pinned.Callable == null)
            throw new InvalidDataException("Expected a typed workflow with explicit scheduling.");
        pinned.ValidatePins(catalog);
        return JsonSerializer.Serialize(pinned, Json);
    }
}
