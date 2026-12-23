using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Hosting;

internal sealed partial class BrainApi
{
    private async Task<object> InstallDiscovery(JsonElement data)
    {
        Fields.Object(data, "hourly", "intake");
        (string workflow, string version) = await PrepareDiscovery(store.InstalledSettings());
        return store.InstallDiscovery(
            workflow,
            version,
            Fields.Number(data, "hourly", -1),
            Fields.Text(data, "intake", 16)
        );
    }

    private async Task<(string Workflow, string Version)> PrepareDiscovery(BrainSettings settings)
    {
        JsonElement definition = await Template(settings, true, "Discovery");
        WorkflowDesign design = definition.Deserialize<WorkflowDesign>(WorkflowDesign.Json)!;
        string version = store.Catalog.Active.GetValueOrDefault(design.Id)
            ?? await InstallCallable(design);
        if (store.Catalog.DesignFor(version) is not { } current || !SameDesign(design, current))
            throw new ApiError(409, "review_existing_discovery_revision");
        return (design.Id, version);
    }

    private async Task<JsonElement> PreviewTemplate(JsonElement data)
    {
        BrainSettings settings = store.InstalledSettings();
        if (Fields.Text(data, "capability", 64) is not { } name)
            return await Template(settings, InstallRequested(data));
        Fields.Object(data, "capability");
        if (name == "discovery")
            return await Template(settings, false, "Discovery");
        WorkflowDesign target = ReadDesign("Cognition." + Fields.Key(name), settings);
        if (target.Rows.Any(r => r.IsAi))
            target = WithInference(target, settings);
        return JsonSerializer.SerializeToElement(target, WorkflowDesign.Json);
    }

    private static bool InstallRequested(JsonElement data)
    {
        Fields.Object(data, "install");
        if (!data.TryGetProperty("install", out JsonElement flag))
            return false;
        if (flag.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new ApiError(422, "invalid_install");
        return flag.GetBoolean();
    }

    private static WorkflowDesign ReadDesign(string path, BrainSettings settings)
    {
        using Stream template = typeof(BrainApi).Assembly.GetManifestResourceStream(
            $"Orux.Hosting.{path}.json"
        ) ?? throw new ApiError(422, "missing_brain_template: " + path);
        WorkflowDesign graph = JsonSerializer.Deserialize<WorkflowDesign>(
            template,
            WorkflowDesign.Json
        )!;
        WorkflowRow[] rows = graph.Rows.Select(
            row => row.IsAi
                ? row with { Model = settings.Model, Provider = settings.Provider } : row
        ).ToArray();
        return graph with { Rows = rows };
    }

    private async Task<JsonElement> Template(
        BrainSettings settings,
        bool install,
        string template = "DefaultBrain"
    )
    {
        WorkflowDesign graph = ReadDesign(template, settings);
        bool fresh = !store.BrainInstalled();
        var bindings = new Dictionary<string, string>();
        foreach (string name in graph.Rows.SelectMany(Dependencies).Distinct())
        {
            WorkflowDesign target = ReadDesign("Cognition." + name, settings);
            if (target.Rows.Any(r => r.IsAi))
                target = WithInference(target, settings);
            string? version = store.Catalog.Active.GetValueOrDefault(name);
            if (fresh && version != null && store.Catalog.DesignFor(version) is { } existing
                && !SameDesign(target, existing))
                throw new ApiError(409, "brain_library_name_in_use: " + name);
            if (version == null && install)
                version = await InstallCallable(target);
            if (version == null || store.Catalog.DesignFor(version) is not { } published
                || !Compatible(target, published))
                throw new ApiError(422, "missing_or_incompatible_callable: " + name);
            bindings.Add(name, $"workflow:{name}@{version}");
        }
        WorkflowRow[] rows = graph.Rows.Select(
            row => row with
            {
                Tools = row.Tools?.Select(name => bindings[name]).ToArray(),
                ContextWorkflow = row.ContextWorkflow is { } manager
                    ? manager with { Binding = bindings[manager.Binding] } : null,
            }
        ).ToArray();
        return JsonSerializer.SerializeToElement(graph with { Rows = rows }, WorkflowDesign.Json);
    }

    private static IEnumerable<string> Dependencies(WorkflowRow row) =>
        row.ContextWorkflow is { } manager
            ? (row.Tools ?? []).Append(manager.Binding) : row.Tools ?? [];

    private bool SameDesign(WorkflowDesign template, WorkflowDesign existing) =>
        JsonElement.DeepEquals(
            JsonSerializer.SerializeToElement(
                template.PinTypes(store.Catalog),
                WorkflowDesign.Json
            ),
            JsonSerializer.SerializeToElement(existing, WorkflowDesign.Json)
        );

    private WorkflowDesign WithInference(WorkflowDesign target, BrainSettings settings)
    {
        string[] grants = settings.Provider is { } connection
            ? ["provider/" + connection]
            : [
                "model/" + settings.Model,
                "provider/" + (store.Catalog.Models.FirstOrDefault(
                    m => m.Id == settings.Model
                )?.Provider ?? throw new ApiError(422, "unknown_brain_model")),
            ];
        return target with { Callable = target.Callable! with { Grants = grants } };
    }

    private static bool Compatible(WorkflowDesign expected, WorkflowDesign actual)
    {
        if (actual.Callable is not { } contract
            || !contract.Grants.SequenceEqual(expected.Callable!.Grants))
            return false;
        JsonNode? target = JsonSerializer.SerializeToNode(expected.Callable!.Input.Schema());
        JsonNode? installed = JsonSerializer.SerializeToNode(contract.Input.Schema());
        // These tools accept model-supplied arguments. Existing pins retain their own
        // descriptions and expose pagination only when the installed schema supports it.
        if (expected.Id is "remember" or "encode")
        {
            RemoveSourceHelp(target);
            RemoveSourceHelp(installed);
        }
        MatchOptionalFields(expected.Id, target, installed);
        return JsonNode.DeepEquals(target, installed) && JsonElement.DeepEquals(
            JsonSerializer.SerializeToElement(expected.Callable.Outcomes),
            JsonSerializer.SerializeToElement(contract.Outcomes)
        );
    }

    private static void MatchOptionalFields(string id, JsonNode? target, JsonNode? installed)
    {
        if (installed?["properties"] is not JsonObject prior ||
            target?["properties"] is not JsonObject fields)
            return;
        string[] optional = id switch
        {
            "interest" => ["decision", "estimateTokens", "investmentTokens"],
            "predict" => ["procedure", "intention", "intendedCommand", "desiredOutcome"],
            "explore" => ["offset"],
            "attend" => ["checkpoint", "expectedRevision"],
            _ => [],
        };
        foreach (string name in optional)
            if (!prior.ContainsKey(name))
                fields.Remove(name);
        if (id == "interest")
            MatchPair(fields, prior, "priority", "opportunity");
        if (id == "attend")
            MatchPair(fields, prior, "search", "offset");
    }

    // These fields shipped together. Reject partially installed contracts.
    private static void MatchPair(JsonObject fields, JsonObject prior, string first, string second)
    {
        if (prior.ContainsKey(first) || prior.ContainsKey(second))
            return;
        fields.Remove(first);
        fields.Remove(second);
    }

    private static void RemoveSourceHelp(JsonNode? schema)
    {
        if (schema?["properties"]?["sources"] is JsonObject sources)
            sources.Remove("description");
    }

    private async Task<string> InstallCallable(WorkflowDesign graph)
    {
        string id = graph.Id;
        string[] errors = graph.Check(store.Catalog);
        if (errors.Length > 0)
            throw new ApiError(422, id + ": " + errors[0]);
        JsonElement design = JsonSerializer.SerializeToElement(graph, WorkflowDesign.Json);
        WorkflowDraft? draft = store.LibraryDraft(id);
        if (draft != null && !JsonElement.DeepEquals(design, draft.Design))
            throw new ApiError(409, "existing_brain_library_draft: " + id);
        JsonElement request = JsonSerializer.SerializeToElement(
            new { id, dataVersion = 2, design }
        );
        draft ??= (WorkflowDraft)await library.Manage("save", request, Protocol.Owner);
        JsonElement publish = JsonSerializer.SerializeToElement(
            new { id, revision = draft.Revision }
        );
        var result = (WorkflowDraft)await library.Manage("publish", publish, Protocol.Owner);
        return result.Basis!;
    }
}
