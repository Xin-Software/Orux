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

internal sealed class MxcProvider(
    EnvironmentRegistry registry,
    string? state = null,
    BrainCommands? brain = null
)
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
        if (invocation is ProjectOperation && access.Write)
            ledger.ReserveWorkspaceWrite(run, call, access.Workspace!, 8192);
        else
            ledger.LocalIntent(run, call);
        try
        {
            ProcessObservation result = await RunAuthorized(
                invocation,
                access,
                ledger,
                run,
                call,
                cancellation
            );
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

    private async Task<ProcessObservation> RunAuthorized(
        ProcessInvocation invocation,
        EnvironmentAccess access,
        IToolOperations ledger,
        string run,
        string call,
        CancellationToken cancellation
    )
    {
        if (access.Environment is ":host" or ":sandbox")
            return await BrainDispatch.Command(
                brain,
                invocation,
                access,
                ledger,
                run,
                call,
                cancellation
            );
        object contracts = invocation is Executable
            ? ledger.AssignedContracts(run)
            : Array.Empty<object>();
        using IDisposable? credential =
            (invocation as Executable)?.BindCredential(ledger, run, access);
        return await Execute(invocation, access, contracts, cancellation);
    }

    internal async Task<ProcessObservation> Execute(
        ProcessInvocation invocation,
        EnvironmentAccess access,
        object contracts,
        CancellationToken cancellation
    )
    {
        var program = invocation as Executable;
        LaunchPaths paths = registry.PrepareLaunch(invocation, access);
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
}
