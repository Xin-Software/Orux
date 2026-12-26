using Microsoft.Extensions.Primitives;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Tools;
using Orux.Workflows;
using Resource = Orux.Core.Resource;

namespace Orux.Hosting;

/// <summary>Configures and runs the Orux workflow host.</summary>
public static class HostApplication
{
    /// <summary>Starts the host with its catalog, resource grants and modules.</summary>
    public static async Task RunAsync(
        string[] args,
        Catalog? capabilities = null,
        IReadOnlySet<string>? resourceGrants = null,
        IReadOnlyList<IOruxModule>? modules = null,
        IReadOnlyDictionary<string, string?>? settings = null,
        CancellationToken stoppingToken = default)
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException();
        modules ??= [new LocalToolsModule(), new DelegationModule()];
        if (args is ["--admin", .. var commands])
        {
            Environment.ExitCode = await Administration.Execute(commands, modules);
            return;
        }
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(args);
        IConfiguration config = HostConfiguration.Read(settings);
        modules = HostConfiguration.Enabled(config, modules);
        Catalog catalog = HostConfiguration.Register(builder, config, capabilities, resourceGrants);
        byte[] token = HostCredentials.Read(catalog, config);
        string directory = HostConfiguration.StateDirectory(config);
        using FileStream writer = HostStorage.Lock(directory);
        StateCompatibility.Validate(directory);
        var types = new TypeAdministration(directory, catalog);
        catalog.Types = types.Read();
        builder.Services.AddSingleton(types);
        HostConfiguration.ConfigureModules(builder, config, catalog, directory, modules);
        EventIngress? ingress = HostCredentials.RegisterIngress(
            builder,
            config,
            catalog,
            token);
        ExecutionLimits limits = HostPolicy.Apply(config, catalog);
        string? fallback = HostPolicy.ConfigureLibrary(builder, config, catalog, directory);
        HostTelemetry.Configure(builder, config);
        WorkflowEngine.Configure(builder, modules, ingress);
        HostStorage.Register(builder, config, catalog, directory, limits);
        WebApplication app = builder.Build();
        HostCredentials.UseAuthentication(app, token);
        if (config["Installed"] == "true")
            LiveProviders.Configure(app, catalog, modules);
        ServiceRoutes.Map(app, modules, ingress);
        ServiceRoutes.MapResources(app, catalog, types);
        ServiceRoutes.MapMetrics(app);
        ServiceRoutes.MapSessions(app, fallback, catalog);
        ExecutionRoutes.MapRecords(app);
        ExecutionRoutes.MapRuns(app, fallback);
        await app.RunAsync(stoppingToken);
    }
}

file static class HostConfiguration
{
    internal static IConfiguration Read(IReadOnlyDictionary<string, string?>? settings)
    {
        var configuration = new ConfigurationBuilder();
        if (settings?.GetValueOrDefault("Installed") != "true")
            configuration.AddEnvironmentVariables();
        if (settings != null)
            configuration.AddInMemoryCollection(settings);
        return configuration.Build();
    }

    internal static IReadOnlyList<IOruxModule> Enabled(
        IConfiguration config,
        IReadOnlyList<IOruxModule> modules)
    {
        Capacity.Configure(key => config[key]);
        modules = modules
            .Where(
                m =>
                    m is not IConfigurableModule module
                    || config.GetValue($"Modules:{module.Section}:Enabled", true))
            .ToArray();
        foreach (IConfigurableModule module in modules.OfType<IConfigurableModule>())
            module.ValidateConfiguration(config);
        return modules;
    }

    internal static Catalog Register(
        WebApplicationBuilder builder,
        IConfiguration config,
        Catalog? capabilities,
        IReadOnlySet<string>? resourceGrants)
    {
        int slots = int.Parse(config["ORUX_EXECUTION_SLOTS"] ?? "1");
        if (slots is < 1 or > 8)
            throw new InvalidDataException("Execution slots must be between one and eight");
        builder.Services.AddSingleton(new ExecutionConcurrency(slots));
        Catalog catalog = capabilities ?? new Catalog();
        builder.Services.AddSingleton(catalog);
        catalog.Access.Configure(Protocol.Owner, resourceGrants);
        builder.Logging.SetMinimumLevel(
            Enum.Parse<LogLevel>(config["ORUX_LOG_LEVEL"] ?? "Warning", true));
        return catalog;
    }

    internal static string StateDirectory(IConfiguration config)
    {
        string directory = Path.GetFullPath(config["ORUX_STATE"] ?? "orux-state");
        if (OperatingSystem.IsWindows())
            PrivateFiles.DirectoryAt(directory);
        else
            Directory.CreateDirectory(
                directory,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        if (
            !OperatingSystem.IsWindows()
            && (File.GetUnixFileMode(directory) & (UnixFileMode)63) != 0
        )
            throw new InvalidOperationException("The state directory must be private (0700)");
        return directory;
    }

    internal static void ConfigureModules(
        WebApplicationBuilder builder,
        IConfiguration config,
        Catalog catalog,
        string directory,
        IReadOnlyList<IOruxModule> modules)
    {
        foreach (string gate in new[] { "choice", "text", "structured" })
            catalog.Register(gate, $"orux-{gate}-v2");
        builder.Services.AddSingleton<IWorkflowInvocations>(
            sp => sp.GetRequiredService<SqliteDatabase>().Invocations);
        foreach (IOruxModule module in modules)
            module.Configure(builder.Services, catalog, directory, config);
    }
}

internal static class BearerToken
{
    internal static bool Valid(string? token) =>
        token is { Length: >= 32 and <= 256 }
        && token[0] != '='
        && token.TrimEnd('=').All(c => char.IsAsciiLetterOrDigit(c) || "-._~+/".Contains(c));

    internal static bool Matches(IHeaderDictionary headers, byte[] expected)
    {
        string header = headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return false;
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(header[7..]));
        return CryptographicOperations.FixedTimeEquals(hash, expected);
    }
}

file static class HostCredentials
{
    internal static byte[] Read(Catalog catalog, IConfiguration config)
    {
        if (!BearerToken.Valid(config["ORUX_TOKEN"]))
            throw new InvalidOperationException(
                "Set ORUX_TOKEN to a random 32–256 character bearer token");
        return Secret(catalog, config, "ORUX_TOKEN");
    }

    private static byte[] Secret(Catalog catalog, IConfiguration config, string name)
    {
        string? value = config[name];
        if (value is not { Length: >= 32 and <= 256 })
            throw new InvalidOperationException(
                $"Set {name} to a random token of 32–256 characters");
        catalog.Secrets.Register(value);
        return SHA256.HashData(Encoding.UTF8.GetBytes(value));
    }

    internal static EventIngress? RegisterIngress(
        WebApplicationBuilder builder,
        IConfiguration config,
        Catalog catalog,
        byte[] token)
    {
        string? eventSecret = config["ORUX_EVENT_SECRET"];
        string source = config["ORUX_EVENT_SOURCE"] ?? "configured-source";
        EventIngress? ingress = null;
        string? apiToken = config["ORUX_EVENT_TOKEN"];
        string? previous = config["ORUX_PREVIOUS_EVENT_SECRET"];
        if (previous != null && eventSecret == null)
            throw new InvalidDataException("Previous event secret requires a current signing key");
        if (eventSecret != null || apiToken != null)
        {
            if (
                source.Length is 0 or > 64
                || !source.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            )
                throw new InvalidDataException("Invalid event source");
            byte[]? tokenHash = EventToken(config, catalog, token);
            builder.Services.AddSingleton(
                sp => new ResumeInput(
                "wait-event",
                sp.GetRequiredService<SqliteDatabase>().Events.EventValue,
                "Wait for event",
                sp.GetRequiredService<SqliteDatabase>().Events.HasEventReceipt));
            ingress = new EventIngress(
                source,
                new[] { eventSecret, previous }.OfType<string>().ToArray(),
                tokenHash);
            catalog.Register("wait-event", "orux-wait-event-v2");
        }
        var skills = new Skills(config["ORUX_SKILLS"]);
        builder.Services.AddSingleton(skills);
        catalog.RegisterResources(skills);
        builder.Services.AddSingleton(new Profiles(config["ORUX_PROFILES"], skills, catalog));
        if (ingress != null)
            catalog.AddResource(
                new Resource(
"event-subscription",
source,
1,
"v1",
"Signed external event source"));
        if (skills.Metadata.Any())
            catalog.Register("skill", "orux-skill-v2");
        return ingress;
    }

    private static byte[]? EventToken(
        IConfiguration config,
        Catalog catalog,
        byte[] token)
    {
        var hashes = new List<byte[]> { token };
        byte[]? tokenHash = null;
        foreach (
            string name in new[]
            {
                "ORUX_EVENT_TOKEN",
                "ORUX_EVENT_SECRET",
                "ORUX_PREVIOUS_EVENT_SECRET",
            }
        )
        {
            if (config[name] == null)
                continue;
            byte[] hash = Secret(catalog, config, name);
            if (hashes.Any(other => CryptographicOperations.FixedTimeEquals(hash, other)))
                throw new InvalidDataException("Configure distinct source and API credentials");
            hashes.Add(hash);
            if (name == "ORUX_EVENT_TOKEN")
                tokenHash = hash;
        }
        return tokenHash;
    }

    internal static void UseAuthentication(WebApplication app, byte[] token)
    {
        app.UseWebSockets();
        app.Use(
            async (ctx, next) =>
            {
                try
                {
                    if (
                        ctx.Request.Path != "/health/live"
                        && ctx.Request.Path != "/health/ready"
                        && ctx.Request.Path != "/v1/events"
                    )
                    {
                        Authenticate(ctx, token);
                    }
                    await next();
                }
                catch (ApiError error) when (!ctx.Response.HasStarted)
                {
                    ctx.Response.StatusCode = error.Status;
                    await ctx.Response.WriteAsJsonAsync(new { error = error.Message });
                }
                catch (SqliteException error)
                    when (error.SqliteErrorCode == 13 && !ctx.Response.HasStarted)
                {
                    ctx.Response.StatusCode = 507;
                    await ctx.Response.WriteAsJsonAsync(new { error = "storage_full" });
                }
                catch (JsonException) when (!ctx.Response.HasStarted)
                {
                    ctx.Response.StatusCode = 400;
                    await ctx.Response.WriteAsJsonAsync(new { error = "invalid_json" });
                }
            });
    }

    private static void Authenticate(HttpContext ctx, byte[] token)
    {
        if (!BearerToken.Matches(ctx.Request.Headers, token) && !GrantAccess.Authenticate(ctx))
        {
            ctx.Response.Headers.WWWAuthenticate = "Bearer";
            throw new ApiError(401, "unauthorized");
        }
        if (!ctx.RequestServices.GetRequiredService<Execution>().Ready)
            throw new ApiError(503, "starting");
    }
}

file static class HostPolicy
{
    internal static ExecutionLimits Apply(IConfiguration config, Catalog catalog)
    {
        ExecutionLimits limits =
            config["ORUX_LIMITS"] != null
                ? ExecutionLimits.Load(config["ORUX_LIMITS"])
                : ExecutionLimits.Validate(
                    config.GetSection("Limits").Get<ExecutionLimits>() ?? new(),
                    key => config["Limits:" + key] != null);
        string policyDigest = Convert.ToHexStringLower(
            SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(limits with { Weekly = null })));
        catalog.AddResource(
            new Resource(
                "execution-policy",
                "default",
                1,
                policyDigest,
                "Run-level resource limits"));
        if (limits.Weekly != null && config["Invocation:Total"] == null)
            catalog.CallLimits = catalog.CallLimits with { Total = 256 };
        if (config["ORUX_INVOCATION_LIMITS"] != null || config.GetSection("Invocation").Exists())
        {
            catalog.CallLimits = config["ORUX_INVOCATION_LIMITS"] is { } path
                ? InvocationLimits.Load(path)
                : InvocationLimits.Validate(
                    config.GetSection("Invocation").Get<InvocationLimits>()! with
                    {
                        Total = config.GetValue("Invocation:Total", catalog.CallLimits.Total),
                    });
            catalog.AddResource(
                new(
                    "execution-policy",
                    "invocations",
                    1,
                    Convert.ToHexStringLower(
                        SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(catalog.CallLimits))),
                    "Workflow invocation limits"));
        }
        CallableWorkflow.Load(catalog, config["ORUX_CALLABLES"]);
        catalog.SealPolicy(
            catalog
                .Resources.SingleOrDefault(r => r.Type == "endpoint" && r.Id == "delegation")
                ?.Revision,
            limits);
        return limits;
    }

    internal static string? ConfigureLibrary(
        WebApplicationBuilder builder,
        IConfiguration config,
        Catalog catalog,
        string directory)
    {
        string? workflows = config["ORUX_WORKFLOWS"];
        catalog.ShowExamples = config["ORUX_EXAMPLE_WORKFLOWS"] == "1";
        if (
            !int.TryParse(config["ORUX_WORKFLOW_CACHE_ENTRIES"] ?? "16", out int capacity)
            || capacity is < 1 or > 256
        )
            throw new InvalidDataException("Workflow cache capacity must be between 1 and 256");
        builder.Services.AddSingleton(
            new WorkflowDirectory(
                Path.GetFullPath(workflows ?? Path.Combine(directory, "workflows")),
                capacity));
        builder.Services.AddSingleton<WorkflowLibrary>();
        builder.Services.AddSingleton<BrainApi>();
        return config["ORUX_DEFAULT_WORKFLOW"];
    }
}

internal static class HostTelemetry
{
    internal static void Configure(WebApplicationBuilder builder, IConfiguration config)
    {
        builder.WebHost.UseUrls($"http://127.0.0.1:{int.Parse(config["ORUX_PORT"] ?? "7331")}");
        builder.WebHost.ConfigureKestrel(
            k =>
            {
                k.Limits.MaxRequestBodySize = Capacity.Current.TransportBytes;
                k.Limits.MaxConcurrentConnections = 64;
                k.Limits.MaxConcurrentUpgradedConnections = 32;
            });
        Register(
            builder.Services,
            config["OTEL_EXPORTER_OTLP_ENDPOINT"],
            Environment.GetEnvironmentVariable("OTEL_SDK_DISABLED") ?? config["OTEL_SDK_DISABLED"]);
    }

    internal static void Register(IServiceCollection services, string? endpoint, string? disabled)
    {
        if (string.IsNullOrWhiteSpace(endpoint) || bool.TryParse(disabled, out bool off) && off)
            return;
        var receiver = new Uri(endpoint);
        services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService("orux"))
            .WithTracing(t => t.AddSource(Observability.Name)
                .AddOtlpExporter(options => options.Endpoint = receiver))
            .WithMetrics(m => m.AddMeter(Observability.Name)
                .AddOtlpExporter(options => options.Endpoint = receiver));
    }
}

file static class WorkflowEngine
{
    internal static void Configure(
        WebApplicationBuilder builder,
        IReadOnlyList<IOruxModule> modules,
        EventIngress? ingress)
    {
        var activities = new ActivityRegistry(builder.Services);
        builder.Services.AddSingleton<OperationTokens>();
        activities.AddWorkflowActivities();
        DecisionActivities.Register(activities);
        if (ingress != null)
            activities.AddWorkflowActivity<WaitForEvent>(
                new(
                    "Wait for event",
                    [],
                    ["done"],
                    [],
                    ["result"],
                    InputSchema: JsonSerializer.SerializeToElement(new { type = "null" }),
                    OutputSchema: JsonSerializer.SerializeToElement(new { type = "string" })));
        foreach (IOruxModule module in modules)
            module.RegisterActivities(activities);
        activities.AddAuthorableActivity<ReadSkill>();
    }
}

internal static class StateCompatibility
{
    internal static void Validate(string directory)
    {
        const string message = "Use a fresh ORUX_STATE for the native runtime.";
        if (File.Exists(Path.Combine(directory, "elsa.db")))
            throw new InvalidDataException(message);
        string path = Path.Combine(directory, "orux.db");
        if (!File.Exists(path))
            return;
        try
        {
            using var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = path,
                    Mode = SqliteOpenMode.ReadOnly,
                    Pooling = false
                }.ToString());
            connection.Open();
            if (!ExecutionCheckpointsMap.Exists(connection))
                throw new InvalidDataException(message);
        }
        catch (SqliteException error) when (error.SqliteErrorCode is 11 or 26)
        {
            throw new InvalidDataException(message, error);
        }
    }

}

internal static class HostStorage
{
    internal static FileStream Lock(string directory) =>
        new(
            Path.Combine(directory, "writer.lock"),
            FileMode.OpenOrCreate,
            FileAccess.ReadWrite,
            FileShare.None);

    internal static void Register(
        WebApplicationBuilder builder,
        IConfiguration config,
        Catalog catalog,
        string directory,
        ExecutionLimits limits)
    {
        int databaseMiB = int.Parse(config["ORUX_DATABASE_MIB"] ?? "512");
        builder.Services.AddSingleton<ActiveRunRegistry>();
        builder.Services.AddSingleton(
            sp => new SqliteDatabase(
            Path.Combine(directory, "orux.db"),
            limits,
            databaseMiB,
            catalog,
            sp.GetRequiredService<ActiveRunRegistry>(),
            bool.Parse(config["ORUX_CAPTURE_EVIDENCE"] ?? "true")));
        builder.Services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Documents);
        builder.Services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Experiments);
        builder.Services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Changes);
        builder.Services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Personal);
        builder.Services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Beliefs);
        builder.Services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Procedures);
        builder.Services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Activation);
        builder.Services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().DispatchQueue);
        builder.Services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Commitments);
        builder.Services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Access);
        builder.Services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Records);
        builder.Services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Blocks);
        builder.Services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Tools);
        builder.Services.AddSingleton<DocumentRequests>();
        builder.Services.AddSingleton<ExecutionRecordRequests>();
        builder.Services.AddSingleton(
            sp =>
                new DocumentEmbeddings(sp.GetRequiredService<DocumentQueries>(), catalog, config));
        builder.Services.AddHostedService(sp => sp.GetRequiredService<DocumentEmbeddings>());
        builder.Services.AddSingleton<IRunAdmission>(
            sp => sp.GetRequiredService<SqliteDatabase>().Admission);
        builder.Services.AddSingleton<ISessionQueries>(
            sp => sp.GetRequiredService<SqliteDatabase>().SessionStore);
        builder.Services.AddSingleton<ISessionStore>(
            sp => sp.GetRequiredService<SqliteDatabase>().SessionStore);
        builder.Services.AddSingleton<IResourceAccounting>(
            sp =>
                sp.GetRequiredService<SqliteDatabase>().Accounting);
        builder.Services.AddSingleton<IExecutionRecords>(
            sp => sp.GetRequiredService<SqliteDatabase>().ExecutionRecords);
        builder.Services.AddSingleton<IWorkflowDefinitions>(
            sp =>
                sp.GetRequiredService<SqliteDatabase>().Definitions);
        builder.Services.AddSingleton<IHumanInteractions>(
            sp => sp.GetRequiredService<SqliteDatabase>().Interactions);
        builder.Services.AddSingleton<IRunDispatch>(
            sp => sp.GetRequiredService<SqliteDatabase>().Dispatch);
        builder.Services.AddSingleton<IBlockState>(
            sp => sp.GetRequiredService<SqliteDatabase>().BlockState);
        builder.Services.AddSingleton<IResourceUse>(
            sp => sp.GetRequiredService<SqliteDatabase>().ToolOperations);
        builder.Services.AddSingleton<IToolOperations>(
            sp => sp.GetRequiredService<SqliteDatabase>().ToolOperations);
        builder.Services.TryAddSingleton<ICheckpoints>(
            sp => sp.GetRequiredService<SqliteDatabase>().Checkpoints);
        builder.Services.AddSingleton<Execution>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<Execution>());
        builder.Services.AddHostedService(sp => sp.GetRequiredService<WorkflowLibrary>());
        builder.Services.AddSingleton<IExecutionMaintenance, BrainWorker>();
    }
}

file static class ServiceRoutes
{
    internal static void Map(
        WebApplication app,
        IReadOnlyList<IOruxModule> modules,
        EventIngress? ingress)
    {
        foreach (IHttpModule module in modules.OfType<IHttpModule>())
            module.MapEndpoints(app);
        if (ingress != null)
            app.MapPost(
                "/v1/events",
                (HttpContext ctx, SqliteDatabase db, Execution execution) =>
                    execution.Ready ? ingress.Receive(ctx, db)
                        : throw new ApiError(503, "starting"));
        app.MapPost("/v1/runs/{id}/reconcile", Recovery.Reconcile);
        app.MapGet("/health/live", () => Results.Ok());
        app.MapMethods(
            "/health/ready",
            ["HEAD", "GET"],
            (HttpContext ctx, Execution execution) =>
            {
                ctx.Response.Headers["X-Orux-Pid"] = Environment.ProcessId.ToString();
                return execution.Ready ? Results.Ok() : Results.StatusCode(503);
            });
    }

    internal static void MapResources(WebApplication app, Catalog catalog, TypeAdministration types)
    {
        if (catalog.Access.RefreshEnvironments != null)
            app.Use(
                async (context, next) =>
                {
                    if (context.Request.Path.StartsWithSegments("/v1"))
                        context.RequestServices.GetRequiredService<GrantCommands>()
                            .RefreshEnvironments();
                    await next();
                });
        app.MapGet(
            "/v1/models/{provider}",
            (HttpContext ctx, string provider, bool? refresh) =>
                Protocol.DiscoverModels(ctx, catalog, provider, refresh == true));
        app.MapGet(
            "/v1/types/{id}/dependencies",
            (string id) =>
            {
                if (!WorkflowDesign.Identifier(id))
                    throw new ApiError(422, "invalid_type_id");
                return types.References(id);
            });
        app.MapGet("/v1/types", () => catalog.Types);
        app.MapPost(
            "/v1/types/{action}",
            (string action, JsonElement data) =>
                types.Manage(action, data));
        app.MapGet(
            "/v1/resources",
            (string? type, int? offset, int? limit) =>
            {
                if (offset is < 0 or > 512 || limit is < 1 or > 128)
                    throw new ApiError(422, "resource_page_limit");
                return catalog
                    .Discover(Protocol.Owner)
                    .Where(r => type == null || r.Type == type)
                    .Skip(offset ?? 0)
                    .Take(limit ?? 128);
            });
        app.MapGet(
            "/v1/runs/{id}/resources",
            (string id, ToolCommands db) => db.Resolved(Protocol.Owner, id));
        app.MapGet(
            "/v1/capabilities",
            () => Protocol.Capabilities(catalog));
    }

    internal static void MapMetrics(WebApplication app)
    {
        app.MapGet(
            "/v1/runs/{id}/metrics",
            (ExecutionQueries db, string id) => db.Metrics(Protocol.Owner, id));
        app.MapPost(
            "/v1/runs/{id}/metrics",
            async (HttpContext ctx, ExecutionQueries db, string id) =>
            {
                using JsonDocument document = await JsonDocument.ParseAsync(
                    ctx.Request.Body,
                    cancellationToken: ctx.RequestAborted);
                JsonElement data = document.RootElement;
                Fields.Object(data, "name", "value");
                if (
                    !data.TryGetProperty("value", out JsonElement v)
                    || v.ValueKind != JsonValueKind.Number
                    || !v.TryGetDouble(out double value)
                )
                    throw new ApiError(422, "invalid_metric");
                return db.RecordMetric(
                    Protocol.Owner,
                    id,
                    Fields.Text(data, "name", 48) ?? "",
                    value);
            });
        app.MapGet(
            "/v1/history",
            (ExecutionQueries db, string workflow, int? limit) =>
                db.History(Protocol.Owner, workflow, limit ?? 16));
        app.MapGet(
            "/v1/runs/{id}/annotations",
            (ExecutionQueries db, string id) => db.Annotations(Protocol.Owner, id));
        app.MapPost(
            "/v1/runs/{id}/annotations",
            async (HttpContext ctx, ExecutionQueries db, string id) =>
            {
                using JsonDocument body = await JsonDocument.ParseAsync(
                    ctx.Request.Body,
                    cancellationToken: ctx.RequestAborted);
                Fields.Object(body.RootElement, "note");
                return db.Annotate(
                    Protocol.Owner,
                    id,
                    Fields.Text(body.RootElement, "note", 512)
                        ?? throw new ApiError(422, "missing_note"));
            });
        app.MapGet(
            "/v1/executions/{id}/children",
            (string id, IExecutionRecords db, string? after, int? limit) =>
                db.ChildInvocations(Protocol.Owner, id, after, limit ?? 50));
        app.MapGet(
            "/v1/runs/{id}/usage",
            (string id, bool? inclusive, IResourceAccounting db) =>
                db.GetUsage(Protocol.Owner, id, inclusive ?? true));
    }

    internal static void MapSessions(WebApplication app, string? fallback, Catalog catalog)
    {
        app.MapGet(
            "/v1/sessions",
            (ISessionQueries db) => db.Sessions(Protocol.Owner));
        app.MapGet(
            "/v1/sessions/{id}",
            (string id, ISessionQueries db) => db.Session(Protocol.Owner, id));
        app.MapPost(
            "/v1/sessions",
            async (HttpContext ctx, ISessionStore db) =>
            {
                using JsonDocument body = await JsonDocument.ParseAsync(
                    ctx.Request.Body,
                    cancellationToken: ctx.RequestAborted);
                return Protocol.CreateSession(db, Protocol.Owner, body.RootElement, fallback);
            });
        app.MapPost(
            "/v1/workflows/manage/{action}",
            async (HttpContext ctx, string action, WorkflowLibrary library) =>
            {
                using JsonDocument doc = await JsonDocument.ParseAsync(
                    ctx.Request.Body,
                    cancellationToken: ctx.RequestAborted);
                return await library.Manage(action, doc.RootElement, Protocol.Owner);
            });
        app.MapGet("/v1/workflows", () => Protocol.Workflows(catalog));
    }
}

internal static class ExecutionRoutes
{
    internal static Run Submit(
        HttpContext context,
        IRunAdmission store,
        JsonElement request,
        string? fallback,
        string? key = null)
    {
        Submission submission = GrantAccess.SubmissionFor(context, request, key, fallback, store);
        return store.Admit(Protocol.Owner, submission);
    }

    internal static void DispatchBrain(BrainDispatch brain, IRunAdmission runs) =>
        brain.AdvanceBrain(input => runs.Admit(Protocol.Owner, input));

    internal static void MapRecords(WebApplication app)
    {
        RouteGroupBuilder group = app.MapGroup("/v1/executions");
        void Read(string route, string action) => group.MapGet(
            route,
            (HttpRequest request, IExecutionRecords db) => Record(request, db, action));
        Read("", "list");
        Read("/{executionId}", "detail");
        Read("/{executionId}/occurrences", "occurrences");
        Read("/{executionId}/occurrences/{occurrenceId}", "occurrence");
        Read(
            "/{executionId}/occurrences/{occurrenceId}/evidence/{direction}/{portId}",
            "value-evidence");
        Read("/{executionId}/models", "models");
        Read("/{executionId}/models/{invocationId}/evidence/{direction}", "model-evidence");
        Read("/{executionId}/tools", "tools");
        Read("/{executionId}/tools/{invocationId}/evidence", "tool-evidence");
        group.MapPost(
            "/{executionId}/expire-evidence",
            (HttpRequest request, IExecutionRecords db) => Record(request, db, "expire-evidence"));
    }

    private static object? Record(HttpRequest request, IExecutionRecords db, string action)
    {
        var fields = new Dictionary<string, object?>(request.RouteValues);
        foreach (string name in new[] { "after", "workflow", "status" })
            if (request.Query.TryGetValue(name, out StringValues value))
                fields[name] = value.ToString();
        if (request.Query.TryGetValue("limit", out StringValues limit))
            fields["limit"] = int.TryParse(limit, out int count)
                ? count : throw new ApiError(422, "invalid_record_page");
        return Protocol.ExecutionRecord(
            db,
            request.HttpContext.RequestServices.GetRequiredService<BlockCommands>(),
            "execution/" + action,
            JsonSerializer.SerializeToElement(fields));
    }

    internal static void MapRuns(WebApplication app, string? fallback)
    {
        app.MapGet("/v1/runs", (IRunAdmission db) => db.List(Protocol.Owner));
        app.MapGet(
            "/v1/runs/{id}",
            (string id, IRunAdmission db) => db.Get(Protocol.Owner, id));
        app.MapPost(
            "/v1/runs",
            async (HttpContext ctx, IRunAdmission db) =>
            {
                using JsonDocument body = await JsonDocument.ParseAsync(
                    ctx.Request.Body,
                    cancellationToken: ctx.RequestAborted);
                Run run = Submit(
                    ctx,
                    db,
                    body.RootElement,
                    fallback,
                    ctx.Request.Headers["Idempotency-Key"].FirstOrDefault());
                return Results.Accepted($"/v1/runs/{run.RunId}", run);
            });
        app.MapPost(
            "/v1/runs/{id}/cancel",
            (string id, IRunAdmission db) => db.Cancel(Protocol.Owner, id));
        app.MapGet("/v1/executions/{id}/changes", ExecutionChanges.Stream);
        app.MapGet(
            "/v1/interactions",
            (string? runId, IHumanInteractions db) =>
                db.Interactions(Protocol.Owner, run: runId));
        app.MapGet(
            "/v1/interactions/{id}",
            (string id, IHumanInteractions db) =>
                Protocol.Interaction(db, Protocol.Owner, id));
        app.MapPost(
            "/v1/interactions/{id}/respond",
            async (HttpContext ctx, string id, IHumanInteractions db) =>
            {
                using JsonDocument body = await JsonDocument.ParseAsync(
                    ctx.Request.Body,
                    cancellationToken: ctx.RequestAborted);
                return Protocol.Respond(
                    db,
                    id,
                    body.RootElement,
                    Protocol.Owner);
            });
        app.MapGet(
            "/v1/ws",
            (HttpContext ctx, SqliteDatabase db) => Protocol.Socket(ctx, db, fallback));
    }
}

file sealed class BrainWorker(
    BrainDispatch brain,
    IRunAdmission runs,
    ILogger<BrainWorker> log) : IExecutionMaintenance
{
    public Task PollAsync(CancellationToken cancellationToken)
    {
        try
        {
            ExecutionRoutes.DispatchBrain(brain, runs);
        }
        catch (Exception error)
        {
            log.LogError("Brain delivery failed with {Type}", error.GetType().Name);
        }
        return Task.CompletedTask;
    }
}
