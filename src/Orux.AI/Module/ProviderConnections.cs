using Orux.Application.Resources.Commands;
using Xin.Libs.Framework;
using Orux.Application;
using Orux.Application.Accounting;
using Orux.Application.Ports;
using Orux.Application.Resources;
using Orux.Application.Workflows;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Orux.AI;

internal sealed class ConnectionCapabilities(
    INamedInferenceProvider provider,
    bool authenticated) : IWorkflowResourceValidation
{
    /// <summary>Measures inference request sizes in bytes.</summary>
    public int RequestBytes => Capacity.Current.RequestBytes;
    public string ProviderType => provider.Id;
    public bool Authenticated => authenticated;
    public bool SupportsReasoning => provider.SupportsReasoning;
    public string? Validate(WorkflowRow row)
    {
        if ((row.ReasoningEffort != null
            || row.InferenceSettings?.ContainsKey("reasoningEffort") == true) && !SupportsReasoning)
            return "This connection does not support reasoning effort.";

        if (!string.IsNullOrEmpty(row.Model) && !row.Model.Contains("{{", StringComparison.Ordinal))
        {
            if (!ProviderConnections.ModelId(row.Model))
                return "Invalid model identifier.";

            if (row.Tools is { Length: > 0 }
                && provider.DisableReasoningWithTools(row.Model)
                && row.ReasoningEffort is not (null or "none")
                && !row.ReasoningEffort.Contains("{{", StringComparison.Ordinal))
                return "This model requires reasoning effort none when using tools.";

            try
            {
                provider.PrepareOptions(row.Model, row.ProviderOptions ?? []);
            }
            catch (InvalidDataException)
            {
                return "Unsupported provider options for this model.";
            }
        }
        return null;
    }
}

internal sealed record Connection(
    string Name,
    INamedInferenceProvider Adapter,
    Uri Endpoint,
    string? Credential,
    string? Secret,
    bool Profile = false)
{
    private string Protocol => Adapter is OpenAIProvider && Endpoint == Adapter.DefaultEndpoint
        ? "/responses/v1"
        : string.Empty;

    internal bool Authenticated => Credential == null || Secret != null;
    internal Resource Resource => new(
        "provider",
        Name,
        1,
        Convert.ToHexStringLower(
            SHA256.HashData(
                Encoding.UTF8.GetBytes(
                    $"{Adapter.Id}/{Endpoint.AbsoluteUri}/{Credential}{Protocol}"))),
        "Named inference connection")
    { Capabilities = new ConnectionCapabilities(Adapter, Authenticated) };

    internal static Connection Read(
        IConfigurationSection section,
        Dictionary<string, INamedInferenceProvider> adapters)
    {
        string? type = section["type"];
        string? key = section["credential"];
        if (type == null
            || !adapters.TryGetValue(type, out INamedInferenceProvider? adapter)
            || adapter.UsesApiKey != (key != null))
            throw new InvalidDataException(
                $"Invalid providers.{section.Key}.type or credential reference.");

        string url = section["base_url"] ?? adapter.DefaultEndpoint.AbsoluteUri;
        if (!Uri.TryCreate(url.TrimEnd('/') + "/", UriKind.Absolute, out Uri? uri)
            || !ValidEndpoint(uri))
            throw new InvalidDataException(
                $"Invalid providers.{section.Key} type, endpoint or credential reference.");

        if (uri.AbsolutePath == "/")
            uri = new(uri, "v1/");
        return new(section.Key, adapter, uri, key, section["secret"]);
    }
    private static bool ValidEndpoint(Uri uri)
    {
        if (uri.UserInfo != "" || uri.Query != "" || uri.Fragment != "")
            return false;
        return uri.Scheme == "https" || uri.Scheme == "http" && uri.IsLoopback;
    }
}

internal sealed class ProviderConnections : IModelDiscovery, IDisposable
{
    private volatile Dictionary<string, Connection> connections;
    private readonly Dictionary<string, INamedInferenceProvider> adapters;
    private readonly HttpClient http = ProviderTransport.Create();
    private readonly ModelDiscovery discovery;
    private sealed record Entry(IChatClient Client) { public int Uses; public long Touched; }
    private readonly Dictionary<(Connection, string), Entry> clients = [];
    private long clock;

    public ProviderConnections(
        IConfiguration config,
        IEnumerable<IInferenceProvider> providers,
        ProtectedValues secrets,
        ModelCatalogue? metadata = null)
    {
        adapters = providers.OfType<INamedInferenceProvider>().ToDictionary(p => p.Id);
        connections = Read(config);
        discovery = new ModelDiscovery(() => connections, secrets, metadata ?? new());
    }

    private Dictionary<string, Connection> Read(IConfiguration config) =>
        config.GetSection("Connections").GetChildren()
            .Select(section => Connection.Read(section, adapters))
            .ToDictionary(connection => connection.Name);

    internal void Reload(IConfiguration config, Catalog catalog)
    {
        Dictionary<string, Connection> next = Read(config);
        foreach (Connection connection in next.Values)
            catalog.Secrets.Register(connection.Secret);
        lock (clients)
        {
            connections = next;
            catalog.Access.ReplaceProviders(next.Values.Select(c => c.Resource));
            discovery.RemoveStale();
            foreach (((Connection, string) key, Entry entry) in clients.ToArray())
                if (!Current(key.Item1) && entry.Uses == 0)
                {
                    clients.Remove(key);
                    entry.Client.Dispose();
                }
        }
    }

    private bool Current(Connection connection) =>
        connections.GetValueOrDefault(connection.Name) == connection;

    internal void Register(Catalog catalog)
    {
        foreach (Connection connection in connections.Values)
        {
            catalog.Secrets.Register(connection.Secret);
            catalog.AddResource(connection.Resource);
        }
    }

    internal static bool ModelId(string? model) =>
        model is { Length: > 0 and <= 128 }
        && model.All(c => char.IsAsciiLetterOrDigit(c) || "-_.:/".Contains(c));

    internal bool NativeSchema(string name, string model) =>
        connections.TryGetValue(name, out Connection? c)
        && c.Adapter.Describe(model).StructuredOutput == "supported";

    internal bool Streaming(string name, string model) =>
        connections.TryGetValue(name, out Connection? c)
        && c.Adapter.Describe(model).Streaming == "supported";

    internal GuardedClient Open(
        string name,
        string model,
        int? output,
        int contextBytes,
        string? reasoning,
        float? temperature,
        Dictionary<string, JsonElement>? providerOptions,
        string run,
        IResourceUse resources,
        ICommandBus accounting,
        ExecutionLimits runLimits,
        Action<string> recordBinding)
    {
        if (!connections.TryGetValue(name, out Connection? connection))
            throw new InvalidDataException("unknown_provider_connection");
        resources.DemandResource(run, "provider", name);

        if (!connection.Authenticated)
            throw new InvalidDataException("provider_authentication_required");

        ValidateSettings(connection, model, output, contextBytes, temperature, reasoning);

        Action<ChatOptions>? configure = connection.Adapter.PrepareOptions(
            model,
            providerOptions ?? []);
        resources.RecordResource(run, connection.Resource);
        recordBinding(connection.Resource.Revision);
        lock (clients)
        {
            if (!Current(connection))
                throw new InvalidOperationException("provider_connection_changed");
            (Connection, string) key = (connection, model);
            if (!clients.TryGetValue(key, out Entry? entry))
            {
                if (clients.Count >= 32)
                {
                    KeyValuePair<(Connection, string), Entry> victim = clients
                        .Where(pair => pair.Value.Uses == 0)
                        .OrderBy(pair => pair.Value.Touched)
                        .FirstOrDefault();
                    if (victim.Value == null)
                        throw new InvalidOperationException("provider_client_capacity");
                    clients.Remove(victim.Key);
                    victim.Value.Client.Dispose();
                }
                IChatClient client = connection.Adapter.Connect(
                    model,
                    connection.Endpoint,
                    connection.Secret,
                    http);
                clients.Add(key, entry = new(client));
            }
            entry.Uses++;
            entry.Touched = ++clock;
            return new(
                entry.Client,
                accounting,
                runLimits,
                run,
                new(
                    accounting,
                    runLimits,
                    run,
                    output,
                    null,
                    connection.Adapter.Describe(model).EffectiveBytes(contextBytes),
                    ct => discovery.Resolve(connection, model, ct)),
                () =>
                {
                    lock (clients)
                    {
                        if (--entry.Uses == 0 && !Current(connection))
                        {
                            clients.Remove(key);
                            entry.Client.Dispose();
                        }
                    }
                },
                temperature,
                reasoning,
                connection.Adapter.DisableReasoningWithTools(model),
                configure);
        }
    }

    private static void ValidateSettings(
        Connection connection,
        string model,
        int? output,
        int contextBytes,
        float? temperature,
        string? reasoning)
    {
        if (!ModelId(model) || output is < 1)
            throw new InvalidDataException("invalid_model_settings");
        if (contextBytes is < 256 or > ExecutionLimits.MaximumContextBytes
            || temperature is < 0 or > 2)
            throw new InvalidDataException("invalid_model_settings");
        if (reasoning != null && !connection.Adapter.SupportsReasoning)
            throw new InvalidDataException("invalid_model_settings");
        if (reasoning != null && reasoning is not ("low" or "medium" or "high" or "none"))
            throw new InvalidDataException("invalid_model_settings");
    }

    public Task<object> List(string name, bool refresh, CancellationToken ct) =>
        discovery.List(name, refresh, ct);
    public void Dispose()
    {
        lock (clients)
        {
            foreach (Entry e in clients.Values)
                e.Client.Dispose();
            clients.Clear();
        }
        http.Dispose();
        discovery.Dispose();
    }
}

internal sealed class ModelDiscovery(
    Func<Dictionary<string, Connection>> current,
    ProtectedValues secrets,
    ModelCatalogue metadata) : IDisposable
{
    private readonly HttpClient directory = new(
        new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(5),
        MaxResponseContentBufferSize = 512 * 1024
    };
    private sealed record Cached(
        Connection Source,
        DateTimeOffset At,
        object Models,
        Dictionary<string, InferenceCapabilities> Capabilities);

    internal async Task<InferenceCapabilities> Resolve(
        Connection connection,
        string model,
        CancellationToken ct)
    {
        await List(connection.Name, false, ct);
        lock (discovery)
            if (discovery.TryGetValue(connection.Name, out Cached? cached)
                && cached.Source == connection
                && cached.Capabilities.TryGetValue(model, out InferenceCapabilities? info))
                return info;
        return Describe(connection, model, null);
    }

    private InferenceCapabilities Describe(Connection c, string model, ModelLimits? limits)
    {
        bool trusted = c.Endpoint == c.Adapter.DefaultEndpoint || c.Profile;
        return metadata.Resolve(c.Adapter, model, limits, trusted);
    }
    private readonly Dictionary<string, Cached> discovery = [];

    internal void RemoveStale()
    {
        lock (discovery)
            foreach ((string name, Cached cached) in discovery.ToArray())
                if (current().GetValueOrDefault(name) != cached.Source)
                    discovery.Remove(name);
    }

    public async Task<object> List(string name, bool refresh, CancellationToken ct)
    {
        if (!current().TryGetValue(name, out Connection? c))
            throw new ApiError(404, "unknown_provider_connection");

        if (!c.Authenticated)
            return new
            {
                provider = name,
                status = "authentication_required",
                models = Array.Empty<object>()
            };

        lock (discovery)
            if (!refresh
                && discovery.TryGetValue(name, out Cached? cached)
                && cached.Source == c
                && DateTimeOffset.UtcNow - cached.At < TimeSpan.FromMinutes(10))
                return cached.Models;

        try
        {
            Dictionary<string, ModelLimits>? limits = c.Adapter is ChatCompletionsProvider chat
                ? await chat.DiscoverLimits(c.Endpoint, c.Secret, directory, ct)
                : null;
            IEnumerable<string>? ids = limits?.Keys.ToArray() ?? await c.Adapter.DiscoverModels(
                c.Endpoint,
                c.Secret,
                directory,
                ct);
            if (ids == null)
                return new
                {
                    provider = name,
                    status = "unsupported",
                    models = Array.Empty<object>()
                };

            var capabilities = new Dictionary<string, InferenceCapabilities>();
            var models = ids.Take(256).Where(ProviderConnections.ModelId).Distinct().Select(
                id =>
                {
                    secrets.Reject(id);
                    InferenceCapabilities model = Describe(c, id, limits?.GetValueOrDefault(id));
                    capabilities.Add(id, model);
                    return new
                    {
                        id,
                        capabilities = model with
                        {
                            RequestBytes = model.EffectiveBytes(),
                        },
                    };
                })
                .ToArray();
            var result = new
            {
                provider = name,
                status = "available",
                models,
            };
            lock (discovery)
                if (current().GetValueOrDefault(name) == c)
                    discovery[name] = new(c, DateTimeOffset.UtcNow, result, capabilities);
            return result;
        }
        catch (HttpRequestException e) when (
            e.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return new
            {
                provider = name,
                status = "authentication_rejected",
                models = Array.Empty<object>()
            };
        }
        catch (Exception e) when (!ct.IsCancellationRequested && Unavailable(e))
        {
            return new { provider = name, status = "unavailable", models = Array.Empty<object>() };
        }
    }

    private static bool Unavailable(Exception error) => error switch
    {
        HttpRequestException or OperationCanceledException or JsonException => true,
        InvalidOperationException or KeyNotFoundException => true,
        _ => false
    };

    public void Dispose() => directory.Dispose();
}
