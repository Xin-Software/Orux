using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Elsa.Extensions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Orux.Core;

namespace Orux.AI;

internal sealed record Model(
    Resource Resource,
    Lazy<IChatClient> Client,
    int OutputCap,
    int? InputCap,
    int ContextBytes,
    int? ContextTokens
)
{
    internal GuardedClient Open(
        string run,
        IResourceUse resources,
        IResourceAccounting accounting,
        int? workflowBytes
    )
    {
        resources.RecordResource(run, Resource);
        return new(
            Client.Value,
            accounting,
            run,
            OutputCap,
            InputCap,
            Math.Min(ContextBytes, workflowBytes ?? ContextBytes),
            contextTokens: ContextTokens
        );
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
    int OutputCap = 256,
    int? InputCap = null,
    int? ContextBytes = null,
    int? SimulatorPort = null,
    [property: System.Text.Json.Serialization.JsonIgnore(
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    )]
        int? ContextTokens = null
);

internal sealed class Models : IDisposable
{
    private readonly Dictionary<string, Model> entries = new();
    public Models(
        string mode,
        Catalog catalog,
        IConfiguration config,
        IEnumerable<IInferenceProvider> registrations
    )
    {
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
                    selected.DefaultCredential
                )
            );
            Add(
                catalog,
                providers,
                new(
                    "review",
                    mode,
                    reviewer ?? selected.DefaultModel("review"),
                    workflows,
                    selected.DefaultCredential,
                    128
                )
            );
        }
        if (config["ORUX_MODEL_PROFILES"] is { } file)
        {
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            };
            ModelConfig[]? profiles = JsonSerializer.Deserialize<ModelConfig[]>(
                Skills.ReadFile(file, 16384),
                options
            );
            if (profiles == null || profiles.Length > 16)
                throw new InvalidDataException("Invalid model profile catalogue");
            foreach (ModelConfig profile in profiles)
                Add(catalog, providers, profile);
        }
    }

    private void Add(
        Catalog catalog,
        Dictionary<string, IInferenceProvider> providers,
        ModelConfig p
    )
    {
        if (!ValidIdentity(p, providers) || !ValidWorkflows(p) || !ValidLimits(p)
            || entries.ContainsKey(p.Id))
            throw new InvalidDataException("Invalid model profile or limits");
        IInferenceProvider provider = providers[p.Provider];
        (Func<IChatClient>? createClient, string? binding) = provider.Prepare(p);
        // Preserve existing checkpoint bindings for the original unmodified aliases.
        string identity = p.Id is "default" or "review"
            ? $"{p.Provider}/{p.Model}/{p.OutputCap}/v1"
            : JsonSerializer.Serialize(p);
        identity += binding;
        string revision = Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes(identity))
        );
        InferenceCapabilities capabilities = provider.Describe(p.Model);
        if (p.ContextTokens is { } window)
            capabilities = capabilities with
            {
                ContextTokens = Math.Min(window, capabilities.ContextTokens ?? window),
            };
        capabilities = capabilities with
        {
            RequestBytes = capabilities.EffectiveBytes(p.ContextBytes),
        };
        var resource = new Resource(
            "model",
            p.Id,
            1,
            revision,
            $"{p.Provider} model with {p.OutputCap} completion token limit"
        )
        {
            Capabilities = capabilities,
        };
        entries.Add(
            p.Id,
            new(
                resource,
                new Lazy<IChatClient>(createClient),
                p.OutputCap,
                p.InputCap,
                capabilities.RequestBytes.Value,
                capabilities.ContextTokens
            )
        );
        if (!catalog.Resources.Any(r => r.Type == "provider" && r.Id == p.Provider))
            catalog.AddResource(
                new Resource("provider", p.Provider, 1, "v1", "Configured inference adapter")
            );
        catalog.AddResource(resource);
        catalog.RegisterModel(new(p.Id, p.Provider, p.Model, revision, p.Workflows));
    }

    private static bool ValidIdentity(
        ModelConfig p,
        Dictionary<string, IInferenceProvider> providers
    )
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
                    && w.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            );

    private static bool ValidLimits(ModelConfig p)
    {
        if (p.InputCap is < 512 or > 1048576 || p.OutputCap is < 1 or > 16384)
            return false;
        return p.ContextBytes is not (< 256 or > Capacity.MaxRequest)
            && (p.ContextTokens == null || p.ContextTokens > p.OutputCap);
    }

    public Model Resolve(string alias) =>
        entries.TryGetValue(alias, out Model? model)
            ? model
            : throw new InvalidOperationException("unknown_model");

    public void Dispose()
    {
        foreach (Model model in entries.Values)
            if (model.Client.IsValueCreated)
                model.Client.Value.Dispose();
    }
}
