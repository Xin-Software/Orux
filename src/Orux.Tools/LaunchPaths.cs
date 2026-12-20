using Orux.Core;

namespace Orux.Tools;

public sealed partial record EnvironmentRegistry
{
    private Sandbox? Authorize(ProcessInvocation invocation, EnvironmentAccess access)
    {
        if (invocation is ProjectOperation project)
        {
            if (access.Workspace != project.Workspace || access.Environment != "")
                throw new SandboxFailure("invalid_project_access");
            return null;
        }
        if (!Environments.TryGetValue(access.Environment, out Sandbox? env)
            || env.Revision != access.Revision)
            throw new SandboxFailure("environment_revision_changed");
        if (access.Workspace != env.Workspace || access.Write && env.Access != "write")
            throw new SandboxFailure("environment_access_denied");
        return env;
    }

    internal LaunchPaths PrepareLaunch(ProcessInvocation invocation, EnvironmentAccess access)
    {
        Sandbox? env = Authorize(invocation, access);
        Mount? project = access.Workspace == null ? null : Projects[access.Workspace];
        string mode = access.Write ? "write" : "read";
        if (project == null)
            mode = "none";
        Mount? home = env != null && env.Access == mode ? env.Home : null;
        int seconds = env?.TimeoutSeconds ?? 30;
        if (seconds is < 1 or > 600)
            throw new SandboxFailure("invalid_environment_timeout");
        (string? workspace, Dictionary<string, string> shared) =
            ResolvePaths(project, ref home, access, env);
        Mount[] programs = env?.Programs ?? [];
        return new(
            home,
            project,
            workspace,
            shared,
            mode,
            seconds,
            programs,
            env?.Network ?? "none"
        );
    }

    private static (string? Workspace, Dictionary<string, string> Shared) ResolvePaths(
        Mount? project,
        ref Mount? home,
        EnvironmentAccess access,
        Sandbox? env
    )
    {
        Dictionary<string, string> shared = [];
        string? workspace = project?.Path;
        try
        {
            foreach (Mount mount in env?.Programs ?? [])
                StoragePaths.ValidateDirectory(mount.Path);
            if (home != null)
                StoragePaths.ValidateDirectory(home.Path);
            if (access.Subdirectory is { } relative)
            {
                if (project == null)
                    throw new SandboxFailure("invalid_child_directory");
                workspace = StoragePaths.Descendant(project.Path, relative);
                home = null;
                foreach ((string? directory, string? permission) in env?.Shared ?? [])
                {
                    string path = StoragePaths.Descendant(project.Path, directory);
                    if (
                        Path.GetRelativePath(path, workspace).Split(Path.DirectorySeparatorChar)[0]
                            != ".."
                        || Path.GetRelativePath(workspace, path).Split(Path.DirectorySeparatorChar)[
                            0
                        ] != ".."
                    )
                        throw new SandboxFailure("overlapping_shared_directory");
                    shared.Add(path, access.Write ? permission : "read");
                }
            }
            else if (workspace != null)
                StoragePaths.ValidateDirectory(workspace);
        }
        catch (InvalidDataException)
        {
            throw new SandboxFailure("invalid_storage_path");
        }
        return (workspace, shared);
    }
}
