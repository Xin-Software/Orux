using Orux.Application;
using System.Text.Json;
using Orux.Workflows;

namespace Orux.Hosting;

internal sealed class BrainLibrary(
    ICommandBus commands,
    IQueryBus queries,
    Catalog catalog,
    DiscoveryAdministration discovery,
    BrainProfiles profiles,
    WorkflowLibrary library)
{
    private int installing;

    internal async Task Setup(JsonElement data)
    {
        if (Interlocked.Exchange(ref installing, 1) != 0)
            throw new ApiError(409, "brain_setup_in_progress");
        try
        {
            await Install(data);
        }
        finally
        {
            Interlocked.Exchange(ref installing, 0);
        }
    }

    private async Task Install(JsonElement data)
    {
        Fields.Object(
            data,
            "identity",
            "instructions",
            "model",
            "provider",
            "historyLimit",
            "recallLimit",
            "profile",
            "discovery",
            "template");
        string profile = Fields.Text(data, "profile", 16) ?? "none";
        profiles.RequireProfile(profile);
        long history = Fields.Number(data, "historyLimit", 6);
        long recall = Fields.Number(data, "recallLimit", 3);
        if (history > int.MaxValue || recall > 8)
            throw new ApiError(422, "invalid_brain_limits");
        var settings = new BrainSettings(
            BrainFields.Required(data, "identity", 96),
            BrainFields.Required(data, "instructions", 2048),
            BrainFields.Required(data, "model", 256),
            Fields.Text(data, "provider", 128),
            (int)history,
            (int)recall);
        catalog.Secrets.Reject(data.GetRawText());
        const string id = "orux-brain";
        foreach (string? field in new[]
        {
            settings.Identity, settings.Instructions, settings.Model, settings.Provider,
        })
            if (field != null)
                catalog.Secrets.Reject(field);
        if (queries.Get<BrainInstalledQuery, bool>(new BrainInstalledQuery()).Require())
            throw new ApiError(409, "brain_already_configured");
        string? template = Fields.Text(data, "template", 16);
        bool learn = SetupDiscovery(data);
        if (learn && template == "sequential")
            throw new ApiError(422, "invalid_template");
        JsonElement design = template switch
        {
            null or "callable" => await Template(settings, true),
            "sequential" => JsonSerializer.SerializeToElement(
                ReadDesign("SequentialBrain", settings),
                WorkflowDesign.Json),
            _ => throw new ApiError(422, "invalid_template"),
        };
        (string Workflow, string Version)? discovery = learn ? await PrepareDiscovery(settings)
            : null;
        string version = await PublishCoordinator(id, design);
        _ = commands.Send<ConfigureBrainCommand, int>(
            new ConfigureBrainCommand(settings, id, version, profile, discovery)).Require();
    }

    private static bool SetupDiscovery(JsonElement data)
    {
        if (!data.TryGetProperty("discovery", out JsonElement enabled))
            return false;
        if (enabled.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new ApiError(422, "invalid_discovery");
        return enabled.GetBoolean();
    }

    private Task<string> PublishCoordinator(string id, JsonElement design)
    {
        WorkflowDraft? draft = commands.Send<ReserveBrainSetupCommand, WorkflowDraft?>(
            new ReserveBrainSetupCommand(id, design)).Require();
        return draft?.Basis is { } version
            ? Task.FromResult(version)
            : library.InstallTemplate(id, design, draft, discardOnFailure: true);
    }

    internal async Task<object> InstallDiscovery(JsonElement data)
    {
        Fields.Object(data, "hourly", "intake");
        (string workflow, string version) =
            await PrepareDiscovery(queries.Get<InstalledSettingsQuery, BrainSettings>(
                new InstalledSettingsQuery()).Require());
        return discovery.InstallDiscovery(
            workflow,
            version,
            Fields.Number(data, "hourly", -1),
            Fields.Text(data, "intake", 16));
    }

    private async Task<(string Workflow, string Version)> PrepareDiscovery(BrainSettings settings)
    {
        JsonElement definition = await Template(settings, true, "Discovery");
        WorkflowDesign design = definition.Deserialize<WorkflowDesign>(WorkflowDesign.Json)!;
        string version = catalog.Active.GetValueOrDefault(design.Id)
            ?? await InstallCallable(design);
        if (catalog.DesignFor(version) is not { } current || !SameDesign(design, current))
            throw new ApiError(409, "review_existing_discovery_revision");
        return (design.Id, version);
    }

    internal async Task<JsonElement> PreviewTemplate(JsonElement data)
    {
        BrainSettings settings = queries.Get<InstalledSettingsQuery, BrainSettings>(
            new InstalledSettingsQuery()).Require();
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
            $"Orux.Hosting.{path}.json") ?? throw new ApiError(422, "missing_brain_template: "
                + path);
        WorkflowDesign graph = DiscoveryEvents.Unified
            ? GraphTemplates.Read(path, template)
            : JsonSerializer.Deserialize<WorkflowDesign>(template, WorkflowDesign.Json)!;
        WorkflowRow[] rows = graph.Rows.Select(
            row => row.IsAi
                ? row with
                {
                    Model = settings.Model,
                    Provider =
                     settings.Provider
                } : row).ToArray();
        return graph with { Rows = rows };
    }

    private async Task<JsonElement> Template(
        BrainSettings settings,
        bool install,
        string template = "DefaultBrain")
    {
        WorkflowDesign graph = ReadDesign(template, settings);
        bool fresh = !queries.Get<BrainInstalledQuery, bool>(new BrainInstalledQuery()).Require();
        var bindings = new Dictionary<string, string>();
        foreach (string name in graph.Rows.SelectMany(Dependencies).Distinct())
        {
            WorkflowDesign target = ReadDesign("Cognition." + name, settings);
            if (target.Rows.Any(r => r.IsAi))
                target = WithInference(target, settings);
            string? version = catalog.Active.GetValueOrDefault(name);
            if (fresh && version != null && catalog.DesignFor(version) is { } existing
                && !SameDesign(target, existing))
                throw new ApiError(409, "brain_library_name_in_use: " + name);
            if (version == null && install)
                version = await InstallCallable(target);
            if (version == null || catalog.DesignFor(version) is not { } published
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
            }).ToArray();
        return JsonSerializer.SerializeToElement(graph with { Rows = rows }, WorkflowDesign.Json);
    }

    private static IEnumerable<string> Dependencies(WorkflowRow row) =>
        row.ContextWorkflow is { } manager
            ? (row.Tools ?? []).Append(manager.Binding) : row.Tools ?? [];

    private bool SameDesign(WorkflowDesign template, WorkflowDesign existing) =>
        JsonElement.DeepEquals(
            JsonSerializer.SerializeToElement(
                template.PinTypes(catalog),
                WorkflowDesign.Json),
            JsonSerializer.SerializeToElement(existing, WorkflowDesign.Json));

    private WorkflowDesign WithInference(WorkflowDesign target, BrainSettings settings)
    {
        string[] grants = settings.Provider is { } connection
            ? ["provider/" + connection]
            : [
                "model/" + settings.Model,
                "provider/" + (catalog.Models.FirstOrDefault(
                    m => m.Id == settings.Model)?.Provider
                        ?? throw new ApiError(422, "unknown_brain_model")),
            ];
        return target with { Callable = target.Callable! with { Grants = grants } };
    }

    private static bool Compatible(WorkflowDesign expected, WorkflowDesign actual)
    {
        if (actual.Callable is not { } contract
            || !contract.Grants.SequenceEqual(expected.Callable!.Grants))
            return false;
        return JsonElement.DeepEquals(
            JsonSerializer.SerializeToElement(expected.Callable.Input.Schema()),
            JsonSerializer.SerializeToElement(contract.Input.Schema())) && JsonElement.DeepEquals(
            JsonSerializer.SerializeToElement(expected.Callable.Outcomes),
            JsonSerializer.SerializeToElement(contract.Outcomes));
    }

    private async Task<string> InstallCallable(WorkflowDesign graph)
    {
        string id = graph.Id;
        string[] errors = graph.Check(catalog);
        if (errors.Length > 0)
            throw new ApiError(422, id + ": " + errors[0]);
        JsonElement design = JsonSerializer.SerializeToElement(graph, WorkflowDesign.Json);
        WorkflowDraft? draft = queries.Get<DraftQuery, WorkflowDraft?>(
            new DraftQuery(id)).Require();
        if (draft != null && !JsonElement.DeepEquals(design, draft.Design))
            throw new ApiError(409, "existing_brain_library_draft: " + id);
        return await library.InstallTemplate(id, design, draft, discardOnFailure: false);
    }
}
