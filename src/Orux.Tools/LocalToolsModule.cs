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
                "Enable session attachment tools",
                ["read", "read-write"]
            ),
        };

    /// <summary>Registers the enabled local tools and their resources.</summary>
    public void Configure(
        IServiceCollection services,
        Catalog catalog,
        string stateDirectory,
        IConfiguration config
    )
    {
        var registry = EnvironmentRegistry.Read(stateDirectory);
        bool shell = false;
        foreach (
            IRegisteredTool tool in WorkspaceTools.Load(stateDirectory, catalog, registry)
                .Concat(registry.Load(catalog, config.GetValue<bool>("Sandbox:ShellApproval")))
        )
        {
            if (Environment.UserName == "root")
                throw new InvalidDataException("Local tools require a non-root service account.");
            shell |= tool is ShellTool;
            catalog.AddResource(tool.Resource, requiresExplicitGrant: true);
            catalog.RegisterTool(tool.Resource.Id);
            services.AddSingleton<IRegisteredTool>(tool);
        }
        string? mode = config["ORUX_WORKSPACE_TOOLS"];
        if (mode is not (null or "read" or "read-write"))
            throw new InvalidDataException("Invalid session attachment access.");
        if (mode != null || config.GetValue<bool>("Modules:local_tools:Enabled"))
        {
            var files = new LocalTools(stateDirectory, catalog.Secrets, mode == "read-write");
            services.AddSingleton(files);
            foreach (IRegisteredTool tool in files.Capabilities())
            {
                catalog.AddResource(tool.Resource);
                catalog.RegisterTool(tool.Binding);
                services.AddSingleton(tool);
            }
            if (files.Writable)
                catalog.Register("local", "orux-local-v2");
        }
        if (shell)
        {
            foreach (bool store in new[] { false, true })
            {
                var artifact = new ArtifactTool(catalog.Secrets, store);
                catalog.AddResource(artifact.Resource, requiresExplicitGrant: true);
                catalog.RegisterTool(artifact.Resource.Id);
                services.AddSingleton<IRegisteredTool>(artifact);
            }
        }
    }

    /// <summary>Registers local tool workflow activities with the host.</summary>
    public void RegisterActivities(IModule elsa)
    {
        elsa.AddAuthorableActivity<InvokeTool>();
        if (elsa.Services.Any(
            s => s.ImplementationInstance is LocalTools { Writable: true }
        ))
            elsa.AddAuthorableActivity<LocalTool>();
    }
}
