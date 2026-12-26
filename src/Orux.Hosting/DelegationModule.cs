using Orux.Core;
using Orux.Workflows;
using Orux.Persistence.Sqlite;

namespace Orux.Hosting;

/// <summary>Registers HTTP endpoints supplied by a host module.</summary>
public interface IHttpModule
{
    /// <summary>Maps the module endpoints into the web application.</summary>
    void MapEndpoints(WebApplication app);
}

/// <summary>Configures external workflow delegation and its HTTP callbacks.</summary>
public sealed class DelegationModule : IOruxModule, IConfigurableModule, IHttpModule
{
    /// <summary>Gets the configuration section for delegation.</summary>
    public string Section => "delegation";
    /// <summary>Gets the configurable delegation settings.</summary>
    public IReadOnlyDictionary<string, ModuleSetting> Settings { get; } =
        new Dictionary<string, ModuleSetting>
        {
            [
            "credential"] = new(
            "Delegation:Credential",
            "credential",
            "External service credential reference"),
            ["contract"] = new(
                "ORUX_EXTERNAL_CONTRACT",
                "string",
                "External service contract path"),
        };

    /// <summary>Registers delegation services and resources.</summary>
    public void Configure(
        IServiceCollection services,
        Catalog catalog,
        string stateDirectory,
        IConfiguration config)
    {
        Delegation? endpoint = null;
        string? path = config["ORUX_EXTERNAL_CONTRACT"];
        if (path != null)
        {
            endpoint = new Delegation(path, catalog.Secrets, config);
            catalog.AddResource(
                new(
                "endpoint",
                "delegation",
                1,
                endpoint.Revision,
                "Configured task service"));
            catalog.Register("delegate", "orux-delegate-v2");
            services.AddSingleton(_ => endpoint);
            services.AddSingleton(
                sp => new ResumeInput(
                "delegate",
                sp.GetRequiredService<EventIngressStore>().DelegatedResult,
                "Wait for delegation",
                sp.GetRequiredService<EventIngressStore>().HasDelegatedResult));
        }
        services.AddSingleton<IExecutionMaintenance>(
            sp => new ExternalPolling(
            sp.GetRequiredService<EventIngressStore>(),
            sp.GetRequiredService<SqliteRunLifecycle>(),
            sp.GetRequiredService<Catalog>().Secrets,
            endpoint,
            sp.GetRequiredService<ILogger<DelegationModule>>()));
    }

    /// <summary>Registers workflow activities for external delegation.</summary>
    public void RegisterActivities(ActivityRegistry registry)
    {
        if (registry.Services.Any(s => s.ServiceType == typeof(Delegation)))
        {
            registry.AddAuthorableActivity<StartDelegation>();
            registry.AddWorkflowActivity<WaitForDelegation>(
                new(
                "Wait for delegation",
                [],
                ["done"],
                [],
                ["result"],
                InputSchema: System.Text.Json.JsonSerializer.SerializeToElement(
                    new { type = "null" }),
                OutputSchema: System.Text.Json.JsonSerializer.SerializeToElement(
                    new { type = "string" })));
        }
    }

    /// <summary>Maps the external delegation endpoints.</summary>
    public void MapEndpoints(WebApplication app)
    {
        app.MapGet(
            "/v1/runs/{id}/external",
            (EventIngressStore events, string id) => events.ExternalStatus(Protocol.Owner, id));
        Delegation? endpoint = app.Services.GetService<Delegation>();
        if (endpoint == null)
            return;
        app.MapPost(
            "/v1/runs/{id}/external/cancel",
            (
            HttpContext ctx,
            EventIngressStore events,
            string id) => endpoint.Cancel(
            ctx,
            events,
            id));
        app.MapPost(
            "/v1/runs/{id}/external/input",
            (
            HttpContext ctx,
            EventIngressStore events,
            Catalog catalog,
            string id) => endpoint.Respond(
            ctx,
            events,
            catalog.Secrets,
            id));
    }

    private sealed class ExternalPolling(
        EventIngressStore events,
        SqliteRunLifecycle runs,
        ProtectedValues secrets,
        Delegation? endpoint,
        ILogger logger) : IExecutionMaintenance
    {
        public async Task PollAsync(CancellationToken cancellationToken)
        {
            if (events.DueExternal() is not { } external)
                return;
            if (endpoint?.Revision != external.Revision)
            {
                runs.Observe(external.Run, "uncertain");
                return;
            }
            try
            {
                await endpoint.Poll(
                    events,
                    secrets,
                    external.Run,
                    external.Id,
                    cancellationToken);
            }
            catch (Exception e) when (!cancellationToken.IsCancellationRequested && PollFailure(e))
            {
                logger.LogWarning("Status unavailable for run {RunId}", external.Run.RunId);
            }
        }

        private static bool PollFailure(Exception e) =>
            e is HttpRequestException or InvalidOperationException or TaskCanceledException ||
            e is InvalidDataException or System.Text.Json.JsonException or ApiError;
    }
}
