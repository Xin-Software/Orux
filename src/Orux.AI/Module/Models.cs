using Orux.Application.Resources.Commands;
using Orux.Application.Accounting;
using Xin.Libs.Framework;
using Orux.Application;
using Orux.Application.Brain;
using Orux.Application.Ports;
using Orux.Application.Resources;
using Orux.Application.Workflows;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;

namespace Orux.AI;

internal sealed record Model(
    Resource Resource,
    Lazy<IChatClient> Client,
    int? OutputCap,
    int? InputCap,
    int ContextBytes,
    Func<CancellationToken, Task<InferenceCapabilities>> Discover)
{
    internal ContextSections? Sections { get; init; }
    internal string? Reasoning { get; init; }

    internal int? OutputLimit(WorkflowRow row) =>
        OutputCap.HasValue && row.MaxOutputTokens.HasValue
            ? Math.Min(OutputCap.Value, row.MaxOutputTokens.Value)
            : OutputCap ?? row.MaxOutputTokens;

    internal int ContextLimit(WorkflowRow row) =>
        Math.Min(ContextBytes, row.ContextBytes ?? ContextBytes);

    internal GuardedClient Open(
        string run,
        IResourceUse resources,
        ICommandBus accounting,
        ExecutionLimits runLimits,
        WorkflowRow row)
    {
        resources.RecordResource(run, Resource);
        return new(
            Client.Value,
            accounting,
            runLimits,
            run,
            new(
                accounting,
                runLimits,
                run,
                OutputLimit(row),
                InputCap,
                ContextLimit(row),
                Discover,
                Sections),
            reasoning: row.ReasoningEffort ?? Reasoning);
    }
}

/// <summary>Configures a model profile and its inference limits.</summary>
/// <param name="Id">The profile identifier.</param>
/// <param name="Provider">The inference provider identifier.</param>
/// <param name="Model">The model name understood by the provider.</param>
/// <param name="Workflows">The workflows that can use the profile.</param>
/// <param name="CredentialEnvironment">The environment variable that provides credentials.</param>
/// <param name="OutputCap">The maximum completion tokens.</param>
/// <param name="InputCap">The maximum input tokens.</param>
/// <param name="ContextBytes">The maximum retained context size in bytes.</param>
/// <param name="SimulatorPort">The optional port for a simulated provider.</param>
/// <param name="ContextTokens">Optional model context window in tokens.</param>
public sealed record ModelConfig(
    string Id,
    string Provider,
    string Model,
    string[] Workflows,
    string? CredentialEnvironment = null,
    int? OutputCap = null,
    int? InputCap = null,
    int? ContextBytes = null,
    int? SimulatorPort = null,
    [property: System.Text.Json.Serialization.JsonIgnore(
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        int? ContextTokens = null)
{
    /// <summary>Sets the default reasoning effort for an OpenAI profile.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ReasoningEffort { get; init; }

    /// <summary>Uses the legacy Chat Completions fixture at a loopback simulator.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ChatSimulator { get; init; }

    /// <summary>Requests stable prefix breakpoints where the adapter supports them.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool CacheBreakpoints { get; init; }

    /// <summary>Gets preferred brain input size and soft section shares.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ContextSections? Sections { get; init; }
}

internal sealed class Models : IDisposable
{
    private readonly Dictionary<string, Model> entries = new();
    private readonly ModelCatalogue metadata;
    private readonly Dictionary<string, Connection> profiles = [];
    private readonly ModelDiscovery discovery;
    public Models(
        string mode,
        Catalog catalog,
        IConfiguration config,
        IEnumerable<IInferenceProvider> registrations,
        ModelCatalogue metadata)
    {
        this.metadata = metadata;
        discovery = new(() => profiles, catalog.Secrets, metadata);
        Dictionary<string, IInferenceProvider> providers =
            registrations.ToDictionary(p => p.Id, StringComparer.Ordinal);
        if (!providers.TryGetValue(mode, out IInferenceProvider? selected))
            throw new InvalidDataException("Unknown ORUX_PROVIDER");
        string? primary = config["ORUX_MODEL"];
        string? reviewer = config["ORUX_REVIEW_MODEL"] ?? primary;
        string[] workflows = ["agent", "workspace-agent"];
        if (config["Installed"] != "true" || config["ORUX_PROVIDER"] != null)
        {
            Add(
                catalog,
                providers,
                new(
                    "default",
                    mode,
                    primary ?? selected.DefaultModel("default"),
                    workflows,
                    selected.DefaultCredential));
            Add(
                catalog,
                providers,
                new(
                    "review",
                    mode,
                    reviewer ?? selected.DefaultModel("review"),
                    workflows,
                    selected.DefaultCredential));
        }
        if (config["ORUX_MODEL_PROFILES"] is { } file)
        {
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            };
            ModelConfig[]? profiles = JsonSerializer.Deserialize<ModelConfig[]>(
                Skills.ReadFile(file, 16384),
                options);
            if (profiles == null || profiles.Length > 16)
                throw new InvalidDataException("Invalid model profile catalogue");
            foreach (ModelConfig profile in profiles)
                Add(catalog, providers, profile);
        }
    }

    private void Add(
        Catalog catalog,
        Dictionary<string, IInferenceProvider> providers,
        ModelConfig p)
    {
        if (!ValidIdentity(p, providers) || !ValidWorkflows(p) || !ValidLimits(p)
            || entries.ContainsKey(p.Id))
            throw new InvalidDataException("Invalid model profile or limits");
        IInferenceProvider provider = providers[p.Provider];
        (Func<IChatClient>? createClient, string? binding) = provider.Prepare(p);
        string revision = Revision(p, binding);
        InferenceCapabilities capabilities = metadata.Resolve(provider, p.Model).ForProfile(p);
        var resource = new Resource(
            "model",
            p.Id,
            1,
            revision,
            p.OutputCap is { } cap
                ? $"{p.Provider} model with {cap} completion token limit"
                : $"{p.Provider} model with automatic output length")
        {
            Capabilities = capabilities,
        };
        if (provider is ChatCompletionsProvider chat)
            profiles.Add(p.Id, chat.ProfileConnection(p));

        async Task<InferenceCapabilities> Discover(CancellationToken ct)
        {
            if (!profiles.TryGetValue(p.Id, out Connection? connection))
                return capabilities;
            InferenceCapabilities live = await discovery.Resolve(connection, p.Model, ct);
            return live.ForProfile(p);
        }

        entries.Add(
            p.Id,
            new(
                resource,
                new Lazy<IChatClient>(createClient),
                p.OutputCap,
                p.InputCap,
                capabilities.EffectiveBytes(),
                Discover)
            { Sections = p.Sections, Reasoning = p.ReasoningEffort });
        if (!catalog.Resources.Any(r => r.Type == "provider" && r.Id == p.Provider))
            catalog.AddResource(
                new Resource("provider", p.Provider, 1, "v1", "Configured inference adapter"));
        catalog.AddResource(resource);
        catalog.RegisterModel(new(p.Id, p.Provider, p.Model, revision, p.Workflows));
    }

    private static bool ValidIdentity(
        ModelConfig p,
        Dictionary<string, IInferenceProvider> providers)
    {
        if (string.IsNullOrWhiteSpace(p.Id) || p.Id.Length > 64
            || !p.Id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            return false;
        return p.Provider != null && providers.ContainsKey(p.Provider)
            && !string.IsNullOrWhiteSpace(p.Model) && p.Model.Length <= 128;
    }

    private static bool ValidWorkflows(ModelConfig p) =>
        p.Workflows is { Length: > 0 and <= 32 }
            && p.Workflows.All(
                w => !string.IsNullOrEmpty(w) && w.Length <= 64
                    && w.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'));

    private static string Revision(ModelConfig p, string? binding)
    {
        // Preserve existing checkpoint bindings for the original unmodified aliases.
        string identity;
        if (p.Id is "default" or "review")
        {
            identity = $"{p.Provider}/{p.Model}/{p.OutputCap}/v1";
            if (p.Sections != null)
                identity += JsonSerializer.Serialize(p.Sections);
            if (p.ReasoningEffort != null)
                identity += "/" + p.ReasoningEffort;
        }
        else
        {
            identity = JsonSerializer.Serialize(p);
        }
        byte[] data = Encoding.UTF8.GetBytes(identity + binding);
        return Convert.ToHexStringLower(SHA256.HashData(data));
    }

    private static bool ValidOptions(ModelConfig p)
    {
        if (p.ChatSimulator && (p.Provider != "openai" || p.SimulatorPort == null))
            return false;
        if (p.ReasoningEffort == null)
            return true;
        if (p.Provider != "openai")
            return false;
        return p.ReasoningEffort is "none" or "low" or "medium" or "high";
    }

    private static bool ValidLimits(ModelConfig p)
    {
        if (!ValidOptions(p))
            return false;
        if (p.Sections is { } policy && !policy.Valid())
            return false;
        if (p.InputCap is < 512 or > 1048576 || p.OutputCap is < 1)
            return false;
        return p.ContextBytes is not (< 256 or > Capacity.MaxRequest)
            && (p.ContextTokens is null || p.ContextTokens > (p.OutputCap ?? 0));
    }

    public Model Resolve(string alias) =>
        entries.TryGetValue(alias, out Model? model)
            ? model
            : throw new InvalidOperationException("unknown_model");

    public void Dispose()
    {
        discovery.Dispose();
        foreach (Model model in entries.Values)
            if (model.Client.IsValueCreated)
                model.Client.Value.Dispose();
    }
}
