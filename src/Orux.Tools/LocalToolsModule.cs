using Elsa.Features.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Orux.Core;
using Orux.Workflows;

namespace Orux.Tools;

/// <summary>Registers tools and their resource requirements with the host.</summary>
public sealed class LocalToolsModule : IOruxModule, IConfigurableModule
{

    /// <summary>Gets the configuration section for local tools.</summary>
    public string Section => "local_tools";
    /// <summary>Gets the settings recognized by the local tools module.</summary>
    public IReadOnlyDictionary<string, ModuleSetting> Settings { get; } =
        new Dictionary<string, ModuleSetting>
        {
            ["shell_approval"] = new(
                "Sandbox:ShellApproval",
                "boolean",
                "Require a fresh approval before each Shell invocation"
            ),
            ["workspace"] = new(
                "ORUX_WORKSPACE_TOOLS",
                "string",
                "Enable read-only workspace tools",
                ["read"]
            ),
            ["memory_mib"] = new(
                "Sandbox:MemoryMiB",
                "integer",
                "External tool process address-space ceiling in MiB (32–2048)"
            ),
            ["cpu_seconds"] = new(
                "Sandbox:CpuSeconds",
                "integer",
                "External tool per-process CPU ceiling (1–30 seconds)"
            ),
            ["processes"] = new(
                "Sandbox:Processes",
                "integer",
                "External tool process limit (4–128)"
            ),
            ["temporary_mib"] = new(
                "Sandbox:TemporaryMiB",
                "integer",
                "External tool temporary filesystem ceiling in MiB (1–32)"
            ),
            ["commands"] = new("ORUX_COMMANDS", "string", "Command catalogue path"),
            ["network"] = new(
                "ORUX_NETWORK",
                "string",
                "Network access ceiling",
                ["none", "whitelist", "yes"]
            ),
            ["network_targets"] = new("ORUX_NETWORK_TARGETS", "string", "Allowed egress endpoints"),
        };

    /// <summary>Validates configured resource limits for local tools.</summary>
    public void ValidateConfiguration(
        IConfiguration configuration
    ) => SandboxLimits.From(
        configuration
    );

    private static bool WorkspaceEnabled(IConfiguration config, bool commandsEnabled) =>
        config["ORUX_WORKSPACE_TOOLS"] switch
        {
            "read" => true,
            null => commandsEnabled || string.Equals(
                config["Modules:local_tools:Enabled"],
                "true",
                StringComparison.OrdinalIgnoreCase
            ),
            _ => throw new InvalidDataException("ORUX_WORKSPACE_TOOLS accepts read"),
        };

    /// <summary>Registers the enabled local tools and their resources.</summary>
    public void Configure(
        IServiceCollection services,
        Catalog catalog,
        string stateDirectory,
        IConfiguration config
    )
    {
        string? path = config["ORUX_COMMANDS"];
        bool commandsEnabled = path != null;
        bool workspace = WorkspaceEnabled(config, commandsEnabled);
        var registry = EnvironmentRegistry.Read(stateDirectory);
        foreach (
            IRegisteredTool? tool in ToolRegistry
                .Load(stateDirectory, catalog.Secrets, SandboxLimits.From(config))
                .Cast<IRegisteredTool>()
                .Concat(WorkspaceTools.Load(stateDirectory, catalog, registry))
                .Concat(registry.Load(catalog, config.GetValue<bool>("Sandbox:ShellApproval")))
        )
        {
            if (
                Environment.UserName == "root"
                || tool is ToolPackage
                    && (!File.Exists("/usr/bin/bwrap") || !File.Exists("/usr/bin/prlimit"))
        )
                throw new InvalidDataException(
                    "Registered tools require Bubblewrap, prlimit and a non-root service account."
                );
            catalog.AddResource(tool.Resource, requiresExplicitGrant: true);
            catalog.RegisterTool(tool.Resource.Id);
            services.AddSingleton<IRegisteredTool>(tool);
        }
        if (workspace)
        {
            var localTools = new LocalTools(path, stateDirectory, catalog, config);
            services.AddSingleton(localTools);
            foreach (IRegisteredTool tool in localTools.Capabilities)
            {
                catalog.RegisterTool(tool.Binding);
                services.AddSingleton(tool);
            }
            services.AddSingleton<ILocalToolRunner>(sp => sp.GetRequiredService<LocalTools>());
            if (commandsEnabled)
                catalog.Register("local", "orux-local-v2");
        }
        if (services.Any(s => s.ImplementationInstance is ToolPackage or ProcessTool or ShellTool))
        {
            foreach (bool store in new[] { false, true })
            {
                var artifact = new ArtifactTool(catalog.Secrets, store);
                catalog.AddResource(artifact.Resource, requiresExplicitGrant: true);
                catalog.RegisterTool(artifact.Resource.Id);
                services.AddSingleton<IRegisteredTool>(artifact);
            }
            SandboxLimits policy = SandboxLimits.From(config);
            string fingerprint = Convert.ToHexStringLower(
                System.Security.Cryptography.SHA256.HashData(
                System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
                policy
            )
            )
            );
            catalog.AddResource(
                new(
                "sandbox",
                "external-process",
                1,
                fingerprint,
                "Resource ceilings for registered processes"
            )
                { Capabilities = policy }
            );
        }
    }

    /// <summary>Registers local tool workflow activities with the host.</summary>
    public void RegisterActivities(IModule elsa)
    {
        elsa.AddAuthorableActivity<InvokeTool>();
        if (elsa.Services.Any(
            s => s.ImplementationInstance is LocalTools local && local.CommandsEnabled
        ))
            elsa.AddAuthorableActivity<LocalTool>();
    }
}
