using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Orux.Core;
using static Orux.Core.WorkflowDesign;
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
    internal static string Native(this WorkflowDesign pinned, Catalog catalog)
    {
        if (!pinned.UsesExplicitScheduling || pinned.Data?.Version != 2
            || pinned.Callable == null)
            throw new InvalidDataException("Expected a typed workflow with explicit scheduling.");
        IEnumerable<JsonObject> activities = pinned.Rows.Select(
            row => ActivityNode(row, catalog)
        );
        var flow = ControlFlow.For(pinned);
        var connections = pinned.Rows.SelectMany(
            row =>
            flow.Routes(row).Where(r => r.To != "$finish")
                .Select(
                    r => new
                    {
                        source = new { activity = row.Id, port = r.Id },
                        target = new { activity = r.To, port = "In" },
                    }
                )
        );
        JsonObject native = JsonSerializer.SerializeToNode(
            new
            {
                definitionId = pinned.Id,
                name = pinned.Title,
                version = 1,
                root = new
                {
                    id = "root",
                    type = "Elsa.Flowchart",
                    version = 1,
                    start = pinned.Start,
                    activities,
                    connections,
                },
            },
            Json
        )!.AsObject();
        return Render(native);
    }

    internal static string Render(JsonNode native) => native.ToJsonString(FileJson);

    private static readonly JsonSerializerOptions FileJson = new(Json)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static JsonObject ActivityNode(WorkflowRow row, Catalog catalog)
    {
        BlockDescriptor descriptor = catalog.Activities[row.Kind];
        WorkflowRow projected = row with
        {
            Routes = row
                .Routes.Select(r => r with { To = r.To == "$finish" ? "$finish" : null })
                .ToArray(),
        };
        JsonObject node = JsonSerializer.SerializeToNode(
            new
            {
                id = row.Id,
                type = descriptor.NativeType,
                version = descriptor.Version,
                settings = new
                {
                    typeName = "String",
                    expression = new
                    {
                        type = "Literal",
                        value = JsonSerializer.Serialize(projected, FileJson),
                    },
                },
            },
            Json
        )!.AsObject();
        if (row.Kind == "Loop")
            node["iterations"] = LoopNative(row);
        if (row.HasOperation)
            node["operation"] = OperationNative(row);
        node["customProperties"] = new JsonObject
        {
            ["mergeMode"] = row.Kind == "Join" ? "Merge" : "Cascade",
        };
        foreach (ActivityField field in descriptor.Configuration ?? [])
            if (field.Included(row))
                node[field.Name] = Literal(
                    field.Type,
                    row.Configuration?.GetValueOrDefault(field.Name, field.Default) ?? field.Default
                );
        return node;
    }

    internal static JsonNode OperationNative(WorkflowRow row) => JsonSerializer.SerializeToNode(
        new
        {
            id = row.Id + "__operation",
            type = "Orux.AsyncOperationBlock",
            version = 1,
            runAsynchronously = true,
        }
    )!;

    internal static JsonNode LoopNative(WorkflowRow row) => JsonSerializer.SerializeToNode(
        new
        {
            id = row.Id + "__while",
            type = "Elsa.While",
            version = 1,
            condition = new
            {
                typeName = "Boolean",
                expression = new { type = "OruxLoopContinue" },
            },
            body = new
            {
                id = row.Id + "__iteration",
                type = "Orux.LoopIterationBlock",
                version = 1,
            },
        }
    )!;

    internal static JsonNode Literal(
        string typeName,
        JsonElement value
    ) => JsonSerializer.SerializeToNode(
        new
        {
            typeName,
            expression = new { type = "Literal", value }
        }
    )!;
}
