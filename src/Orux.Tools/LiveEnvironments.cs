using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Orux.Core;

namespace Orux.Tools;

internal sealed class LiveEnvironments(Catalog catalog, string state, IConfiguration config)
{
    private readonly Lock sync = new();
    private readonly bool approval = config.GetValue<bool>("Sandbox:ShellApproval");
    private (DateTime, long) loaded = Stamp(state);

    private static (DateTime, long) Stamp(string directory)
    {
        var file = new FileInfo(EnvironmentRegistry.FilePath(directory));
        return file.Exists ? (file.LastWriteTimeUtc, file.Length) : default;
    }

    internal EnvironmentRegistry Registry { get; private set; } = EnvironmentRegistry.Read(state);

    internal void Install()
    {
        catalog.Access.Execution = Build(Registry);
        catalog.Access.RefreshEnvironments = Refresh;
    }

    private void Refresh(Action<ExecutionResources> publish)
    {
        lock (sync)
        {
            (DateTime, long) stamp = Stamp(state);
            if (stamp == loaded)
                return;
            try
            {
                var next = EnvironmentRegistry.Read(state);
                if (!Extends(next))
                    throw new InvalidDataException("Existing environment policy changed.");
                if (next.Environments.Count > Registry.Environments.Count)
                {
                    ExecutionResources snapshot = Build(next);
                    publish(snapshot);
                    Registry = next;
                }
                loaded = stamp;
            }
            catch (Exception e) when (e is IOException or InvalidDataException
                or UnauthorizedAccessException or JsonException)
            {
                // Keep the last verified catalog available during a failed addition.
                System.Diagnostics.Trace.TraceWarning(
                    "Environment registration unavailable: {0}",
                    e.GetType().Name
                );
            }
        }
    }

    private bool Extends(EnvironmentRegistry next) =>
        Registry.Projects.Count == next.Projects.Count
        && Registry.Projects.All(p => next.Projects.GetValueOrDefault(p.Key) == p.Value)
        && Registry.Environments.All(
            p => next.Environments.TryGetValue(p.Key, out Sandbox? value)
                && JsonSerializer.Serialize(value) == JsonSerializer.Serialize(p.Value)
        );

    private ExecutionResources Build(EnvironmentRegistry registry)
    {
        if (registry.Environments.Count == 0)
            return new([], [], []);
        if (Environment.UserName == "root")
            throw new InvalidDataException("Local tools require a non-root service account.");

        var staging = new Catalog();
        staging.Access.BrainCommands = catalog.Access.BrainCommands;
        var tools = registry.Load(staging, approval, state, catalog.Secrets)
            .Append(new ArtifactTool(catalog.Secrets, false))
            .Append(new ArtifactTool(catalog.Secrets, true))
            .ToDictionary(tool => tool.Binding);
        foreach (IRegisteredTool tool in tools.Values)
            staging.AddResource(tool.Resource);
        var entries = staging.Resources.ToDictionary(r => (r.Type, r.Id));
        if (catalog.Access.StaticResources.Any(r => entries.ContainsKey((r.Type, r.Id))))
            throw new InvalidDataException("Duplicate execution resource.");

        HashSet<string> grants = [];
        foreach (Sandbox env in registry.Environments.Values)
        {
            if (env.GrantEnvironment)
                grants.Add("environment/" + env.Id);
            if (env.GrantShell)
                grants.Add("tool/" + BuiltInTools.Shell);
        }
        return new(entries, tools, grants);
    }
}
