using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Elsa.Extensions;
using Elsa.Features.Services;
using Elsa.Persistence.Dapper.Extensions;
using Elsa.Persistence.Dapper.Services;
using Elsa.Workflows.Runtime;
using Elsa.Workflows.Runtime.Entities;
using FluentMigrator.Runner;
using Microsoft.Data.Sqlite;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Tools;
using Orux.Workflows;
using PipelineContributor = Elsa.Workflows.IActivityExecutionPipelineContributor;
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
        CancellationToken stoppingToken = default
    )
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
        var types = new TypeAdministration(directory, catalog);
        catalog.Types = types.Read();
        builder.Services.AddSingleton(types);
        string connection = HostStorage.Connection(directory);
        HostConfiguration.ConfigureModules(builder, config, catalog, directory, modules);
        EventIngress? ingress = HostCredentials.RegisterIngress(
            builder,
            config,
            catalog,
            token
        );
        ExecutionLimits limits = HostPolicy.Apply(config, catalog);
        string? fallback = HostPolicy.ConfigureLibrary(builder, config, catalog, directory);
        HostTelemetry.Configure(builder, config);
        IModule elsa = WorkflowEngine.Configure(builder, modules, ingress);
        EngineStorage.Configure(builder, config, connection, elsa);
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
        IReadOnlyList<IOruxModule> modules
    )
    {
        Capacity.Configure(key => config[key]);
        modules = modules
            .Where(
                m =>
                    m is not IConfigurableModule module
                    || config.GetValue($"Modules:{module.Section}:Enabled", true)
            )
            .ToArray();
        foreach (IConfigurableModule module in modules.OfType<IConfigurableModule>())
            module.ValidateConfiguration(config);
        return modules;
    }

    internal static Catalog Register(
        WebApplicationBuilder builder,
        IConfiguration config,
        Catalog? capabilities,
        IReadOnlySet<string>? resourceGrants
    )
    {
        int slots = int.Parse(config["ORUX_EXECUTION_SLOTS"] ?? "1");
        if (slots is < 1 or > 8)
            throw new InvalidDataException("Execution slots must be between one and eight");
        builder.Services.AddSingleton(new ExecutionConcurrency(slots));
        Catalog catalog = capabilities ?? new Catalog();
        builder.Services.AddSingleton(catalog);
        catalog.Access.Configure(Protocol.Owner, resourceGrants);
        builder.Logging.SetMinimumLevel(
            Enum.Parse<LogLevel>(config["ORUX_LOG_LEVEL"] ?? "Warning", true)
        );
        builder.Logging.AddFilter(
            "Elsa.Workflows.Middleware.Activities.ExceptionHandlingMiddleware",
            LogLevel.None
        );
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
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            );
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
        IReadOnlyList<IOruxModule> modules
    )
    {
        foreach (string gate in new[] { "choice", "text", "structured" })
            catalog.Register(gate, $"orux-{gate}-v2");
        builder.Services.AddSingleton<IWorkflowInvocations>(
            sp =>
                sp.GetRequiredService<RunStore>()
        );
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
                "Set ORUX_TOKEN to a random 32–256 character bearer token"
            );
        return Secret(catalog, config, "ORUX_TOKEN");
    }

    private static byte[] Secret(Catalog catalog, IConfiguration config, string name)
    {
        string? value = config[name];
        if (value is not { Length: >= 32 and <= 256 })
            throw new InvalidOperationException(
                $"Set {name} to a random token of 32–256 characters"
            );
        catalog.Secrets.Register(value);
        return SHA256.HashData(Encoding.UTF8.GetBytes(value));
    }

    internal static EventIngress? RegisterIngress(
        WebApplicationBuilder builder,
        IConfiguration config,
        Catalog catalog,
        byte[] token
    )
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
                sp.GetRequiredService<RunStore>().EventValue,
                "Wait for event",
                sp.GetRequiredService<RunStore>().HasEventReceipt
            )
            );
            ingress = new EventIngress(
                source,
                new[] { eventSecret, previous }.OfType<string>().ToArray(),
                tokenHash
            );
            catalog.Register("wait-event", "orux-wait-event-v2");
        }
        var skills = new Skills(config["ORUX_SKILLS"]);
        builder.Services.AddSingleton(skills);
        catalog.RegisterResources(skills);
        builder.Services.AddSingleton(new Profiles(config["ORUX_PROFILES"], skills, catalog));
        if (ingress != null)
            catalog.AddResource(
                new Resource("event-subscription", source, 1, "v1", "Signed external event source")
            );
        if (skills.Metadata.Any())
            catalog.Register("skill", "orux-skill-v2");
        return ingress;
    }

    private static byte[]? EventToken(
        IConfiguration config,
        Catalog catalog,
        byte[] token
    )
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
            }
        );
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
                    key => config["Limits:" + key] != null
                );
        string policyDigest = Convert.ToHexStringLower(
            SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(limits with { Weekly = null }))
        );
        catalog.AddResource(
            new Resource(
                "execution-policy",
                "default",
                1,
                policyDigest,
                "Run-level resource limits"
            )
        );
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
                    }
                );
            catalog.AddResource(
                new(
                    "execution-policy",
                    "invocations",
                    1,
                    Convert.ToHexStringLower(
                        SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(catalog.CallLimits))
                    ),
                    "Workflow invocation limits"
                )
            );
        }
        CallableWorkflow.Load(catalog, config["ORUX_CALLABLES"]);
        catalog.SealPolicy(
            catalog
                .Resources.SingleOrDefault(r => r.Type == "endpoint" && r.Id == "delegation")
                ?.Revision,
            limits
        );
        return limits;
    }

    internal static string? ConfigureLibrary(
        WebApplicationBuilder builder,
        IConfiguration config,
        Catalog catalog,
        string directory
    )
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
                capacity
            )
        );
        builder.Services.AddSingleton<WorkflowLibrary>();
        builder.Services.AddSingleton<BrainApi>();
        return config["ORUX_DEFAULT_WORKFLOW"];
    }
}

file static class HostTelemetry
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
            }
        );
        OpenTelemetryBuilder telemetry = builder
            .Services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService("orux"));
        bool export = config["OTEL_EXPORTER_OTLP_ENDPOINT"] != null;
        telemetry.WithTracing(
            t =>
            {
                t.AddSource(Observability.Name);
                if (export)
                    t.AddOtlpExporter(
                        o =>
                            o.Endpoint = new Uri(config["OTEL_EXPORTER_OTLP_ENDPOINT"]!)
                    );
            }
        );
        telemetry.WithMetrics(
            m =>
            {
                m.AddMeter(Observability.Name);
                if (export)
                    m.AddOtlpExporter(
                        o =>
                            o.Endpoint = new Uri(config["OTEL_EXPORTER_OTLP_ENDPOINT"]!)
                    );
            }
        );
    }
}

file static class WorkflowEngine
{
    internal static IModule Configure(
        WebApplicationBuilder builder,
        IReadOnlyList<IOruxModule> modules,
        EventIngress? ingress
    )
    {
        builder.Services.AddSingleton<PipelineContributor, ActivityEvidence>();
        builder.Services.AddSingleton<PipelineContributor, FlowchartExecution>();
        IModule elsa = builder.Services.CreateModule();
        elsa.Configure<Elsa.Common.Features.MediatorFeature>();
        elsa.Configure<Elsa.Workflows.Features.FlowchartFeature>();
        // Native instance locks serialize dispatcher and background-bookmark resumes before
        // either loads state. The local client alone permits competing checkpoint writes.
        elsa.Configure<CompletionWorkerFeature>();
        builder.Services.Configure<Elsa.Common.DistributedHosting.DistributedLockingOptions>(
            options => options.AllowLocalLockProviderInDistributedRuntime = true
        ); // Orux remains a single-host SQLite server.
        elsa.UseWorkflows(
            w =>
                w.WithDefaultWorkflowExecutionPipeline().WithDefaultActivityExecutionPipeline()
        );
        elsa.AddActivity<Elsa.Workflows.Activities.Workflow>();
        elsa.AddActivity<Elsa.Workflows.Activities.Sequence>();
        elsa.AddActivity<Elsa.Workflows.Activities.Parallel>();
        elsa.AddActivity<Elsa.Workflows.Activities.If>();
        elsa.AddActivity<Elsa.Workflows.Activities.Flowchart.Activities.Flowchart>();
        elsa.AddActivity<Elsa.Workflows.Runtime.Activities.Event>();
        elsa.AddActivity<WorkflowBlock>();
        elsa.AddActivity<AsyncOperationBlock>();
        builder.Services.AddSingleton<OperationTokens>();
        builder.Services.AddNotificationHandler<OperationResumed>();
        elsa.AddWorkflowActivities();
        DecisionActivities.Register(elsa);
        elsa.AddNativeMemoryTypes();
        if (ingress != null)
            elsa.AddWorkflowActivity<WaitForEvent>(
                new(
                    "Wait for event",
                    [],
                    ["done"],
                    [],
                    ["result"],
                    InputSchema: JsonSerializer.SerializeToElement(new { type = "null" }),
                    OutputSchema: JsonSerializer.SerializeToElement(new { type = "string" })
                )
            );
        foreach (IOruxModule module in modules)
            module.RegisterActivities(elsa);
        elsa.AddAuthorableActivity<ReadSkill>();
        return elsa;
    }
}

file static class EngineStorage
{
    internal static void Configure(
        WebApplicationBuilder builder,
        IConfiguration config,
        string connection,
        IModule elsa
    )
    {
        elsa.UseDapper(
            store =>
            {
                store.DbConnectionProvider = _ => new SqliteDbConnectionProvider(connection);
                store.UseMigrations(
                    runner =>
                        runner
                            .AddSQLite()
                            .WithGlobalConnectionString(connection)
                            .ScanIn(
                                typeof(Elsa.Persistence.Dapper.Migrations.Management.Initial)
                                    .Assembly,
                                typeof(WorkflowParentIndex).Assembly
                            )
                            .For.Migrations()
                );
            }
        );
        elsa.UseWorkflowManagement(
            management =>
            {
                management.UseDapper();
                // Orux owns public execution records. Optional native payloads stay excluded;
                // operationResult remains mandatory even when log output capture is off.
                management.SetDefaultLogPersistenceMode(
                    Elsa.Workflows.LogPersistence.LogPersistenceMode.Exclude
                );
            }
        );
        elsa.UseWorkflowRuntime(runtime => runtime.UseDapper());
        elsa.Apply();
        if (!bool.Parse(config["ORUX_ENGINE_DIAGNOSTICS"] ?? "false"))
        {
            builder.Services.AddScoped<
                ILogRecordSink<ActivityExecutionRecord>,
                DisabledEngineDiagnostics
            >();
            builder.Services.AddScoped<
                ILogRecordSink<WorkflowExecutionLogRecord>,
                DisabledEngineDiagnostics
            >();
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
            FileShare.None
        );

    internal static string Connection(string directory)
    {
        string database = Path.Combine(directory, "elsa.db");
        if (File.Exists(database))
        {
            using var existing = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = database,
                    // A killed writer can leave a journal that SQLite must recover on read.
                    Mode = SqliteOpenMode.ReadWrite,
                    Pooling = false,
                }.ToString()
            );
            existing.Open();
            using SqliteCommand schema = existing.CreateCommand();
            schema.CommandText = "SELECT 1 FROM sqlite_schema WHERE name='__EFMigrationsHistory'";
            if (schema.ExecuteScalar() != null)
                throw new InvalidDataException(
                    "EF workflow database detected. "
                        + "Start the Dapper host with a fresh ORUX_STATE directory."
                );
        }
        else if (File.Exists(Path.Combine(directory, "orux.db")))
            throw new InvalidDataException(
                "Application ledger without its Elsa database. "
                    + "Restore the pair or use a fresh ORUX_STATE directory."
            );
        return new SqliteConnectionStringBuilder { DataSource = database }.ToString();
    }

    internal static void Register(
        WebApplicationBuilder builder,
        IConfiguration config,
        Catalog catalog,
        string directory,
        ExecutionLimits limits
    )
    {
        int databaseMiB = int.Parse(config["ORUX_DATABASE_MIB"] ?? "512");
        builder.Services.AddSingleton<ActiveRunRegistry>();
        builder.Services.AddSingleton(
            sp => new RunStore(
            Path.Combine(directory, "orux.db"),
            limits,
            databaseMiB,
            catalog,
            sp.GetRequiredService<ActiveRunRegistry>(),
            bool.Parse(config["ORUX_CAPTURE_EVIDENCE"] ?? "true")
        )
        );
        builder.Services.AddSingleton<DocumentRequests>();
        builder.Services.AddSingleton(
            sp => new DocumentEmbeddings(sp.GetRequiredService<RunStore>(), config)
        );
        builder.Services.AddHostedService(sp => sp.GetRequiredService<DocumentEmbeddings>());
        builder.Services.AddSingleton<IRunAdmission>(sp => sp.GetRequiredService<RunStore>());
        builder.Services.AddSingleton<ISessionStore>(sp => sp.GetRequiredService<RunStore>());
        builder.Services.AddSingleton<IResourceAccounting>(
            sp =>
                sp.GetRequiredService<RunStore>().Accounting
        );
        builder.Services.AddSingleton<IExecutionRecords>(sp => sp.GetRequiredService<RunStore>());
        builder.Services.AddSingleton<IWorkflowDefinitions>(
            sp =>
                sp.GetRequiredService<RunStore>().Definitions
        );
        builder.Services.AddSingleton<IHumanInteractions>(sp => sp.GetRequiredService<RunStore>());
        builder.Services.AddSingleton<IRunDispatch>(sp => sp.GetRequiredService<RunStore>());
        builder.Services.AddSingleton<IBlockState>(sp => sp.GetRequiredService<RunStore>());
        builder.Services.AddSingleton<IResourceUse>(sp => sp.GetRequiredService<RunStore>());
        builder.Services.AddSingleton<IToolOperations>(sp => sp.GetRequiredService<RunStore>());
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
        EventIngress? ingress
    )
    {
        foreach (IHttpModule module in modules.OfType<IHttpModule>())
            module.MapEndpoints(app);
        if (ingress != null)
            app.MapPost(
                "/v1/events",
                (HttpContext ctx, RunStore db, Execution execution) =>
                    execution.Ready ? ingress.Receive(ctx, db) : throw new ApiError(503, "starting")
            );
        app.MapPost("/v1/runs/{id}/reconcile", Recovery.Reconcile);
        app.MapGet("/health/live", () => Results.Ok());
        app.MapMethods(
            "/health/ready",
            ["HEAD", "GET"],
            (HttpContext ctx, Execution execution) =>
            {
                ctx.Response.Headers["X-Orux-Pid"] = Environment.ProcessId.ToString();
                return execution.Ready ? Results.Ok() : Results.StatusCode(503);
            }
        );
    }

    internal static void MapResources(WebApplication app, Catalog catalog, TypeAdministration types)
    {
        if (catalog.Access.RefreshEnvironments != null)
            app.Use(
                async (context, next) =>
                {
                    if (context.Request.Path.StartsWithSegments("/v1"))
                        context.RequestServices.GetRequiredService<RunStore>()
                            .RefreshEnvironments();
                    await next();
                }
            );
        app.MapGet(
            "/v1/models/{provider}",
            (HttpContext ctx, string provider, bool? refresh) =>
                Protocol.DiscoverModels(ctx, catalog, provider, refresh == true)
        );
        app.MapGet(
            "/v1/types/{id}/dependencies",
            (string id) =>
            {
                if (!WorkflowDesign.Identifier(id))
                    throw new ApiError(422, "invalid_type_id");
                return types.References(id);
            }
        );
        app.MapGet("/v1/types", () => catalog.Types);
        app.MapPost(
            "/v1/types/{action}",
            (string action, JsonElement data) =>
                types.Manage(action, data)
        );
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
            }
        );
        app.MapGet(
            "/v1/runs/{id}/resources",
            (string id, RunStore db) => db.Resolved(Protocol.Owner, id)
        );
        app.MapGet(
            "/v1/capabilities",
            () => Protocol.Capabilities(catalog)
        );
    }

    internal static void MapMetrics(WebApplication app)
    {
        app.MapGet(
            "/v1/runs/{id}/metrics",
            (RunStore db, string id) => db.Metrics(Protocol.Owner, id)
        );
        app.MapPost(
            "/v1/runs/{id}/metrics",
            async (HttpContext ctx, RunStore db, string id) =>
            {
                using JsonDocument document = await JsonDocument.ParseAsync(
                    ctx.Request.Body,
                    cancellationToken: ctx.RequestAborted
                );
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
                    value
                );
            }
        );
        app.MapGet(
            "/v1/history",
            (RunStore db, string workflow, int? limit) =>
                db.History(Protocol.Owner, workflow, limit ?? 16)
        );
        app.MapGet(
            "/v1/runs/{id}/annotations",
            (RunStore db, string id) => db.Annotations(Protocol.Owner, id)
        );
        app.MapPost(
            "/v1/runs/{id}/annotations",
            async (HttpContext ctx, RunStore db, string id) =>
            {
                using JsonDocument body = await JsonDocument.ParseAsync(
                    ctx.Request.Body,
                    cancellationToken: ctx.RequestAborted
                );
                Fields.Object(body.RootElement, "note");
                return db.Annotate(
                    Protocol.Owner,
                    id,
                    Fields.Text(body.RootElement, "note", 512)
                        ?? throw new ApiError(422, "missing_note")
                );
            }
        );
        app.MapGet(
            "/v1/executions/{id}/children",
            (string id, RunStore db, string? after, int? limit) =>
                db.ChildInvocations(Protocol.Owner, id, after, limit ?? 50)
        );
        app.MapGet(
            "/v1/runs/{id}/usage",
            (string id, bool? inclusive, IResourceAccounting db) =>
                db.GetUsage(Protocol.Owner, id, inclusive ?? true)
        );
    }

    internal static void MapSessions(WebApplication app, string? fallback, Catalog catalog)
    {
        app.MapGet(
            "/v1/sessions",
            (ISessionStore db) => db.Sessions(Protocol.Owner)
        );
        app.MapGet(
            "/v1/sessions/{id}",
            (string id, ISessionStore db) => db.Session(Protocol.Owner, id)
        );
        app.MapPost(
            "/v1/sessions",
            async (HttpContext ctx, ISessionStore db) =>
            {
                using JsonDocument body = await JsonDocument.ParseAsync(
                    ctx.Request.Body,
                    cancellationToken: ctx.RequestAborted
                );
                return Protocol.CreateSession(db, Protocol.Owner, body.RootElement, fallback);
            }
        );
        app.MapPost(
            "/v1/workflows/manage/{action}",
            async (HttpContext ctx, string action, WorkflowLibrary library) =>
            {
                using JsonDocument doc = await JsonDocument.ParseAsync(
                    ctx.Request.Body,
                    cancellationToken: ctx.RequestAborted
                );
                return await library.Manage(action, doc.RootElement, Protocol.Owner);
            }
        );
        app.MapGet("/v1/workflows", () => Protocol.Workflows(catalog));
    }
}

file static class ExecutionRoutes
{
    internal static void DispatchBrain(RunStore store)
    {
        Submission? input = null;
        try
        {
            if (store.Catalog.Activities.ContainsKey("Managed Agent"))
                input = store.NextBrainActivation() ?? store.NextDiscovery();
            if (input != null)
                store.Admit(Protocol.Owner, input);
        }
        catch (ApiError error) when (error.Message is "brain_changed" or "capacity")
        {
            // The next poll rechecks the current configuration and available capacity.
        }
        catch (ApiError error)
        {
            if (input?.BrainEvent is string id && RunStore.IsDiscovery(id))
                store.FailDiscovery(id, error.Message);
            else
                store.RejectBrainEvent(input?.BrainEvent, error.Message);
        }
    }

    internal static void MapRecords(WebApplication app)
    {
        app.MapGet(
            "/v1/executions",
            (
                RunStore db,
                string? after,
                int? limit,
                string? workflow,
                string? status
            ) => db.Executions(Protocol.Owner, after, limit ?? 50, workflow, status)
        );
        app.MapGet(
            "/v1/executions/{id}",
            (RunStore db, string id) => db.Execution(Protocol.Owner, id)
        );
        app.MapGet(
            "/v1/executions/{id}/occurrences",
            (RunStore db, string id, string? after, int? limit) =>
                db.Occurrences(Protocol.Owner, id, after, limit ?? 50)
        );
        app.MapGet(
            "/v1/executions/{id}/occurrences/{occurrence}",
            (RunStore db, string id, string occurrence) =>
                db.Occurrence(Protocol.Owner, id, occurrence)
        );
        app.MapGet(
            "/v1/executions/{id}/occurrences/{occurrence}/evidence/{direction}/{port}",
            (
                RunStore db,
                string id,
                string occurrence,
                string direction,
                string port
            ) => db.EvidenceValue(Protocol.Owner, id, occurrence, direction, port)
        );
        app.MapGet(
            "/v1/executions/{id}/models",
            (RunStore db, string id, string? after, int? limit) =>
                db.ModelInvocations(Protocol.Owner, id, after, limit ?? 50)
        );
        app.MapGet(
            "/v1/executions/{id}/models/{invocation}/evidence/{direction}",
            (RunStore db, string id, string invocation, string direction) =>
                db.ModelEvidence(Protocol.Owner, id, invocation, direction)
        );
        app.MapGet(
            "/v1/executions/{id}/tools/{invocation}/evidence",
            (RunStore db, string id, string invocation) =>
                db.ToolEvidence(Protocol.Owner, id, invocation)
        );
        app.MapPost(
            "/v1/executions/{id}/expire-evidence",
            (RunStore db, string id) =>
            {
                db.ExpireEvidence(Protocol.Owner, id);
                return new { expired = true };
            }
        );
        app.MapGet(
            "/v1/executions/{id}/tools",
            (RunStore db, string id, string? after, int? limit) =>
                db.ToolInvocations(Protocol.Owner, id, after, limit ?? 50)
        );
    }

    internal static void MapRuns(WebApplication app, string? fallback)
    {
        app.MapGet("/v1/runs", (IRunAdmission db) => db.List(Protocol.Owner));
        app.MapGet(
            "/v1/runs/{id}",
            (string id, IRunAdmission db) => db.Get(Protocol.Owner, id)
        );
        app.MapPost(
            "/v1/runs",
            async (HttpContext ctx, IRunAdmission db) =>
            {
                using JsonDocument body = await JsonDocument.ParseAsync(
                    ctx.Request.Body,
                    cancellationToken: ctx.RequestAborted
                );
                Run run = db.Admit(
                    Protocol.Owner,
                    GrantAccess.SubmissionFor(
                        ctx,
                        body.RootElement,
                        ctx.Request.Headers["Idempotency-Key"].FirstOrDefault(),
                        fallback,
                        db
                    )
                );
                return Results.Accepted($"/v1/runs/{run.RunId}", run);
            }
        );
        app.MapPost(
            "/v1/runs/{id}/cancel",
            (string id, IRunAdmission db) => db.Cancel(Protocol.Owner, id)
        );
        app.MapGet("/v1/executions/{id}/changes", ExecutionChanges.Stream);
        app.MapGet(
            "/v1/interactions",
            (string? runId, IHumanInteractions db) =>
                db.Interactions(Protocol.Owner, run: runId)
        );
        app.MapGet(
            "/v1/interactions/{id}",
            (string id, RunStore db) =>
                Protocol.Interaction(db, Protocol.Owner, id)
        );
        app.MapPost(
            "/v1/interactions/{id}/respond",
            async (HttpContext ctx, string id, RunStore db) =>
            {
                using JsonDocument body = await JsonDocument.ParseAsync(
                    ctx.Request.Body,
                    cancellationToken: ctx.RequestAborted
                );
                return Protocol.Respond(
                    db,
                    id,
                    body.RootElement,
                    Protocol.Owner
                );
            }
        );
        app.MapGet("/v1/ws", (HttpContext ctx, RunStore db) => Protocol.Socket(ctx, db, fallback));
    }
}

file sealed class BrainWorker(RunStore store, ILogger<BrainWorker> log) : IExecutionMaintenance
{
    public Task PollAsync(CancellationToken cancellationToken)
    {
        try
        {
            ExecutionRoutes.DispatchBrain(store);
        }
        catch (Exception error)
        {
            log.LogError("Brain delivery failed with {Type}", error.GetType().Name);
        }
        return Task.CompletedTask;
    }
}
