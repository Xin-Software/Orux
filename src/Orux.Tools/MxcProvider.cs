using System.Text.Json;
using Microsoft.Mxc.Sdk.V1;
using Orux.Core;

namespace Orux.Tools;

internal abstract record ProcessInvocation(string? Operation = null, JsonElement? Input = null);

internal sealed record ProgramIdentity(string Target, string Digest);

internal sealed record Executable(string Path, params string[] Arguments) : ProcessInvocation
{
    internal CommandEnvironment Variables { get; } = new();
    internal bool IsShell { get; init; }
    internal ShellPreview? Preview { get; init; }
    internal ProgramIdentity? Identity { get; init; }

    internal IDisposable? BindCredential(
        IToolOperations ledger,
        string run,
        EnvironmentAccess access
    )
    {
        if (!IsShell)
            return null;
        CommandCredential? credential = (ledger as ICommandCredentials)?.Issue(run, access);
        Variables.Token = credential?.Token;
        return credential;
    }

    internal string[] Argv => System.IO.Path.IsPathFullyQualified(Path)
        ? [Path, .. Arguments] : throw new SandboxFailure("invalid_executable");
}

internal sealed record FileRead(JsonElement Arguments)
    : ProcessInvocation("load_files", Arguments);

internal sealed record ProjectOperation(
    string Workspace,
    string Name,
    JsonElement Arguments
) : ProcessInvocation(Name, Arguments);

internal sealed class MxcProvider(EnvironmentRegistry registry, string? state = null)
{
    internal async Task<ProcessObservation> Dispatch(
        ProcessInvocation invocation,
        GovernedTool tool,
        IToolOperations ledger,
        string run,
        string call,
        CancellationToken cancellation
    )
    {
        ToolDescriptor descriptor = tool.Descriptor;
        if (invocation is Executable && descriptor.Workspace != "environment")
            throw new InvalidDataException("environment_required");
        string revision = tool is ExecutableTool executable
            ? executable.Revision() : MxcRuntime.Digest(descriptor.RequiresApproval);
        if (tool.RuntimeRevision != revision)
            throw ValueSchema.Error(descriptor.Name, "tool_runtime_revision_changed");
        cancellation.ThrowIfCancellationRequested();
        EnvironmentAccess access = invocation is ProjectOperation project
            ? new(
                "",
                "",
                tool.Resource.Revision,
                project.Workspace,
                descriptor.Workspace == "write",
                false,
                ledger.WorkspaceDirectory(run)
            )
            : ledger.SelectedEnvironment(run);
        object contracts = invocation is Executable
            ? ledger.AssignedContracts(run)
            : Array.Empty<object>();
        if (invocation is ProjectOperation && access.Write)
            ledger.ReserveWorkspaceWrite(run, call, access.Workspace!, 8192);
        else
            ledger.LocalIntent(run, call);
        try
        {
            using IDisposable? credential =
                (invocation as Executable)?.BindCredential(ledger, run, access);
            ProcessObservation result = await Execute(invocation, access, contracts, cancellation);
            ledger.SettleProcess(run, call, access, result.ExitCode, null);
            return result;
        }
        catch (SandboxFailure failure)
        {
            ledger.SettleProcess(run, call, access, null, failure.Message);
            cancellation.ThrowIfCancellationRequested();
            if (failure.Message == "output_limit" && invocation is Executable)
                throw ValueSchema.Error(descriptor.Name, "Output exceeded 32768 bytes per stream.");
            if (failure.Message == "executable_unavailable")
                throw ValueSchema.Error(
                    descriptor.Name,
                    "Check read-only program directories, executable identity and interpreter."
                );
            throw new InvalidDataException(failure.Message);
        }
    }

    internal async Task<ProcessObservation> Execute(
        ProcessInvocation invocation,
        EnvironmentAccess access,
        object contracts,
        CancellationToken cancellation
    )
    {
        var program = invocation as Executable;
        LaunchPaths paths = PrepareLaunch(invocation, access);
        var snapshot = new
        {
            sessionId = access.Session,
            environmentId = access.Environment,
            workspace = paths.Workspace,
            shared = paths.Shared,
            timeoutSeconds = paths.Seconds,
            home = paths.Home?.Path ?? (MxcRuntime.Windows ? null : "/tmp"),
            platform = MxcRuntime.Platform,
            shell = MxcRuntime.Shell,
            workingDirectory = paths.WorkingDirectory,
            access = paths.Mode,
            network = paths.Network,
            access.PotentiallyModified,
            contracts,
        };
        // Only the trusted launcher sees this marker. A program can also exit with 126.
        string launchFailure = Guid.NewGuid().ToString("N");
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                variables = program == null ? null : await program.Variables.Load(
                    state,
                    registry.Environments[access.Environment],
                    program.IsShell,
                    program.Preview,
                    cancellation
                ),
                argv = program?.Argv,
                identity = program?.Identity,
                launchFailure,
                programs = paths.Programs,
                operation = invocation.Operation,
                arguments = invocation.Input,
                snapshot,
                projectIdentity = access.Subdirectory == null ? paths.Project?.Identity : null,
                homeIdentity = paths.Home?.Identity,
            },
            JsonSerializerOptions.Web
        );
        if (payload.Length > 60000)
            throw new SandboxFailure("request_limit");
        ContainerRequest request = MxcRuntime.Request(paths);
        ProcessObservation result = await MxcExecution.Run(
            request,
            payload,
            cancellation,
            program?.Preview
        );
        if (result.ExitCode == 126 && result.Stderr == launchFailure)
            throw new SandboxFailure("executable_unavailable");
        return result;
    }

    private Sandbox? Authorize(ProcessInvocation invocation, EnvironmentAccess access)
    {
        if (invocation is ProjectOperation project)
        {
            if (access.Workspace != project.Workspace || access.Environment != "")
                throw new SandboxFailure("invalid_project_access");
            return null;
        }
        if (!registry.Environments.TryGetValue(access.Environment, out Sandbox? env)
            || env.Revision != access.Revision)
            throw new SandboxFailure("environment_revision_changed");
        if (access.Workspace != env.Workspace || access.Write && env.Access != "write")
            throw new SandboxFailure("environment_access_denied");
        return env;
    }

    private LaunchPaths PrepareLaunch(ProcessInvocation invocation, EnvironmentAccess access)
    {
        Sandbox? env = Authorize(invocation, access);
        Mount? project = access.Workspace == null ? null : registry.Projects[access.Workspace];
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
