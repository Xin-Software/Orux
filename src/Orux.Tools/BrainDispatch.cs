using System.Text.Json;
using Orux.Core;

namespace Orux.Tools;

internal static class BrainDispatch
{
    internal static BrainProfile Probe(BrainLaunch launch)
    {
        ProcessObservation probe = Launch(launch, null, null, null, default)
            .GetAwaiter().GetResult();
        if (probe.ExitCode != 0)
            throw new SandboxFailure("brain_probe_failed");
        using JsonDocument result = JsonDocument.Parse(probe.Stdout);
        return launch.Profile with
        {
            Available = true,
            Directory = result.RootElement.GetProperty("directory").GetString()!,
            Tools = result.RootElement.GetProperty("tools").Deserialize<string[]>()!,
            Revision = result.RootElement.GetProperty("identity").GetString()!,
        };
    }

    internal static async Task<ProcessObservation> Command(
        BrainCommands? brain,
        ProcessInvocation invocation,
        EnvironmentAccess access,
        IToolOperations ledger,
        string run,
        string call,
        CancellationToken cancellation
    )
    {
        if (invocation is not Executable { IsShell: true } shell
            || brain == null
            || access.Subdirectory != null)
            throw new SandboxFailure("brain_shell_required");
        BrainLaunch launch = brain.Resolve(access.Environment[1..]);
        BrainProfile profile = launch.Profile;
        if (!profile.Available || access.Revision != profile.Revision)
            throw new SandboxFailure("environment_revision_changed");
        using var channel = CommandBridge.Open(ledger, run, call, profile, cancellation);
        return await Launch(launch, shell, channel, access.Session, cancellation);
    }

    private static Task<ProcessObservation> Launch(
        BrainLaunch launch,
        Executable? shell,
        CommandBridge? channel,
        string? session,
        CancellationToken cancellation
    )
    {
        BrainProfile profile = launch.Profile;
        string? endpoint = channel?.Directory;
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                profile = profile.Profile,
                identity = launch.Identity,
                programs = launch.Programs,
                account = profile.Account,
                directory = profile.Directory,
                argv = shell?.Argv,
                endpoint,
                socketName = channel?.SocketName,
                session,
            },
            JsonSerializerOptions.Web
        );
        if (profile.Profile == "host")
            return BrainHost.Run(
                profile.Account,
                [.. payload, 10],
                cancellation,
                shell?.Preview,
                channel
            );
        if (profile.Profile != "sandbox")
            throw new SandboxFailure("invalid_brain_environment");
        string home = Path.Combine(Path.GetDirectoryName(profile.Directory)!, "home");
        StoragePaths.ValidateDirectory(home);
        StoragePaths.ValidateDirectory(profile.Directory);
        var paths = new LaunchPaths(
            new(home, ""),
            new(profile.Directory, ""),
            profile.Directory,
            [],
            "write",
            30,
            endpoint == null ? launch.Programs : [.. launch.Programs, new(endpoint, "")],
            "none"
        );
        return MxcExecution.Run(
            MxcRuntime.Request(paths, brain: true),
            payload,
            cancellation,
            shell?.Preview,
            drain: true
        );
    }
}
