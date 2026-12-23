using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI;
using Orux.Core;

namespace Orux.AI;

/// <summary>Describes the features a provider offers for an inference model.</summary>
/// <param name="ToolCalling">The level of tool-calling support.</param>
/// <param name="StructuredOutput">The level of structured output support.</param>
/// <param name="Reasoning">The level of reasoning support.</param>
/// <param name="Streaming">The level of response streaming support.</param>
/// <param name="ContextTokens">The model's context limit, when known.</param>
/// <param name="UsageReporting">How the provider reports token usage.</param>
/// <param name="Session">Who manages the inference session.</param>
/// <param name="MaxOutputTokens">The model output ceiling, when known.</param>
/// <param name="RequiresOutputLimit">Whether the protocol requires an output ceiling.</param>
/// <param name="RequestBytes">Optional request limit in bytes.</param>
public sealed record InferenceCapabilities(
    string ToolCalling = "model-dependent",
    string StructuredOutput = "model-dependent",
    string Reasoning = "model-dependent",
    string Streaming = "unknown",
    int? ContextTokens = null,
    string UsageReporting = "unknown",
    string Session = "client-managed",
    int? RequestBytes = null,
    int? MaxOutputTokens = null,
    bool RequiresOutputLimit = false
)
{
    internal InferenceCapabilities ForProfile(ModelConfig profile) => this with
    {
        ContextTokens = profile.ContextTokens is { } window
            ? Math.Min(window, ContextTokens ?? window)
            : ContextTokens,
        RequestBytes = EffectiveBytes(profile.ContextBytes),
    };

    internal int EffectiveBytes(int? profile = null) =>
        Math.Min(
            Capacity.Current.RequestBytes,
            Math.Min(profile ?? Capacity.MaxRequest, RequestBytes ?? Capacity.MaxRequest)
);
}

/// <summary>Describes and prepares an inference provider.</summary>
public interface IInferenceProvider
{
    /// <summary>Gets the provider identifier.</summary>
    string Id { get; }

    /// <summary>Describes the features available for a model.</summary>
    InferenceCapabilities Describe(string model) => new();

    /// <summary>Gets the default credential reference, when one is needed.</summary>
    string? DefaultCredential => null;

    /// <summary>Returns the default model for the alias.</summary>
    string DefaultModel(string alias) => "";

    /// <summary>Prepares a client factory and the profile revision suffix.</summary>
    (Func<IChatClient> CreateClient, string RevisionSuffix) Prepare(ModelConfig profile);
}

internal sealed class FixtureProvider : IInferenceProvider
{
    public string Id => "fixture";
    public InferenceCapabilities Describe(string model) => new(
        "fixture",
        "fixture",
        "unsupported",
        "unsupported",
        UsageReporting: "synthetic"
    );
    public string DefaultModel(string alias) => "fixture-" + alias;
    public (Func<IChatClient>, string) Prepare(ModelConfig profile)
    {
        if (profile.CredentialEnvironment != null || profile.SimulatorPort != null)
            throw new InvalidDataException("Unexpected fixture credential or endpoint");
        return (() => new FixtureClient(), "");
    }
}

/// <summary>Connects named models to a configured inference endpoint.</summary>
public interface INamedInferenceProvider : IInferenceProvider
{
    /// <summary>Gets the endpoint used by default.</summary>
    Uri DefaultEndpoint { get; }

    /// <summary>Gets whether the provider uses an API key.</summary>
    bool UsesApiKey { get; }

    /// <summary>Connects a model using the supplied endpoint and transport.</summary>
    IChatClient Connect(string model, Uri endpoint, string? key, HttpClient transport);

    /// <summary>Lists available models, or returns null when discovery is unsupported.</summary>
    Task<IReadOnlyList<string>?> DiscoverModels(
        Uri endpoint,
        string? key,
        HttpClient http,
        CancellationToken ct
    ) =>
        Task.FromResult<IReadOnlyList<string>?>(null);

    /// <summary>Prepares the provider-specific options for a model.</summary>
    Action<ChatOptions>? PrepareOptions(
        string model,
        IReadOnlyDictionary<string, JsonElement> options
    ) =>
        options.Count == 0 ? null : throw new InvalidDataException("unsupported_provider_options");

    /// <summary>Gets whether the provider can accept reasoning options.</summary>
    bool SupportsReasoning => false;

    /// <summary>Indicates whether tools disable reasoning for a model.</summary>
    bool DisableReasoningWithTools(string model) => false;
}

internal abstract class ChatCompletionsProvider
{
    internal abstract Connection ProfileConnection(ModelConfig profile);

    internal async Task<Dictionary<string, ModelLimits>> DiscoverLimits(
        Uri endpoint,
        string? key,
        HttpClient http,
        CancellationToken ct
    )
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, "models"));
        if (key != null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        using HttpResponseMessage response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
        return doc.RootElement.GetProperty("data").EnumerateArray().Take(256)
            .Where(
                m => m.ValueKind == JsonValueKind.Object
                    && m.TryGetProperty("id", out JsonElement id)
                    && id.ValueKind == JsonValueKind.String
            )
            .DistinctBy(m => m.GetProperty("id").GetString())
            .ToDictionary(m => m.GetProperty("id").GetString()!, ModelLimits.Read);
    }

    public virtual IChatClient Connect(
        string model,
        Uri endpoint,
        string? key,
        HttpClient transport
    ) =>
        Client(model, key ?? "ollama", endpoint, transport);

    protected static readonly HttpClient Shared = ProviderTransport.Create();

    internal static IChatClient Client(
        string model,
        string key,
        Uri? endpoint,
        HttpClient? http = null
    ) => Sdk(key, endpoint, http).GetChatClient(model).AsIChatClient();

    protected static OpenAIClient Sdk(string key, Uri? endpoint, HttpClient? http)
    {
        var options = new OpenAIClientOptions { RetryPolicy = new ClientRetryPolicy(0) };
        options.Transport = new HttpClientPipelineTransport(http ?? Shared);
        if (endpoint != null)
            options.Endpoint = endpoint;
        return new OpenAIClient(new ApiKeyCredential(key), options);
    }
}

internal sealed class OllamaProvider(IConfiguration config)
    : ChatCompletionsProvider, INamedInferenceProvider
{
    public Uri DefaultEndpoint => new("http://127.0.0.1:11434/v1/");
    public bool UsesApiKey => false;
    public string Id => "ollama";
    public InferenceCapabilities Describe(string model) =>
        new(Streaming: "supported", UsageReporting: "reported");
    internal override Connection ProfileConnection(ModelConfig profile)
    {
        if (profile.CredentialEnvironment != null || profile.SimulatorPort != null)
            throw new InvalidDataException("Ollama requires a local endpoint without credentials");
        if (!int.TryParse(config["ORUX_OLLAMA_PORT"] ?? "11434", out int port)
            || port is < 1 or > 65535)
            throw new InvalidDataException("Invalid ORUX_OLLAMA_PORT");
        Uri endpoint = new($"http://127.0.0.1:{port}/v1/");
        return new(profile.Id, this, endpoint, null, null, Profile: true);
    }

    public (Func<IChatClient>, string) Prepare(ModelConfig profile)
    {
        Uri endpoint = ProfileConnection(profile).Endpoint;
        return (() => Client(profile.Model, "ollama", endpoint), $"/loopback/{endpoint.Port}");
    }
}

internal sealed class OpenAIProvider(ProtectedValues secrets, IConfiguration config)
    : ChatCompletionsProvider, INamedInferenceProvider
{
    private static readonly HttpClient Stable = ProviderTransport.Create(true);

    public Uri DefaultEndpoint => new("https://api.openai.com/v1/");
    public bool UsesApiKey => true;
    public bool SupportsReasoning => true;
    public override IChatClient Connect(
        string model,
        Uri endpoint,
        string? key,
        HttpClient transport
    ) => endpoint == DefaultEndpoint
        ? Responses(model, key!, endpoint, transport)
        : base.Connect(model, endpoint, key, transport);

    private static IChatClient Responses(string model, string key, Uri endpoint, HttpClient http)
    {
        OpenAIClient api = Sdk(key, endpoint, http);
#pragma warning disable OPENAI001
        IChatClient sdk = api.GetResponsesClient().AsIChatClient(model);
#pragma warning restore OPENAI001
        return new StatelessResponses(sdk);
    }

    public string Id => "openai";
    public InferenceCapabilities Describe(string model) => new(
        Reasoning: "model-dependent",
        Streaming: "supported",
        UsageReporting: "reported"
    );
    public string DefaultCredential => "OPENAI_API_KEY";
    internal override Connection ProfileConnection(ModelConfig profile)
    {
        string key;
        Uri endpoint = DefaultEndpoint;
        if (profile.SimulatorPort is { } port)
        {
            if (port is < 1 or > 65535 || profile.CredentialEnvironment != null)
                throw new InvalidDataException(
                    "Simulator must use a loopback port and no credential reference"
                );
            key = "offline-simulator";
            endpoint = new($"http://127.0.0.1:{port}/v1/");
        }
        else
        {
            key = Credential(profile);
        }
        return new(profile.Id, this, endpoint, profile.CredentialEnvironment, key, Profile: true);
    }

    public (Func<IChatClient>, string) Prepare(ModelConfig profile)
    {
        Connection connection = ProfileConnection(profile);
        bool stable = profile.CacheBreakpoints && OpenAIBreakpoints.Supported(profile.Model);
        if (profile.SimulatorPort != null && profile.ChatSimulator)
            return (() => Client(profile.Model, connection.Secret!, connection.Endpoint), "");
        return (
            () => Responses(
                profile.Model,
                connection.Secret!,
                connection.Endpoint,
                stable ? Stable : Shared
            ),
            stable ? "/responses/stable/v1" : "/responses/v1"
        );
    }

    private string Credential(ModelConfig profile)
    {
        string[]? qualified = config["ORUX_QUALIFIED_MODELS"]
            ?.Split(',', StringSplitOptions.TrimEntries);
        if (qualified?.Contains(profile.Model) != true
            || string.IsNullOrEmpty(profile.CredentialEnvironment))
        {
            throw new InvalidDataException(
                "OpenAI requires a qualified model and credential reference"
            );
        }
        string key = config[profile.CredentialEnvironment] ?? "";
        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidDataException("Missing OpenAI credential");
        secrets.Register(key);
        return key;
    }
}
