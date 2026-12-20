using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Orux.Core;

namespace Orux.Tools;

internal sealed record BrainLaunch(
    BrainProfile Profile,
    Mount[] Programs,
    string? Identity = null
);

internal sealed class BrainCommands : IBrainCommands
{
    private readonly string state;
    private readonly string account;
    private readonly string directory;
    private readonly bool approval;
    private readonly Lazy<BrainLaunch> host;
    private readonly Lazy<BrainLaunch> sandbox;
    private readonly Lazy<IRegisteredTool> shell;

    private readonly string? programs;
    private readonly Catalog catalog;

    internal BrainCommands(string state, IConfiguration config, Catalog catalog)
    {
        this.state = state;
        this.catalog = catalog;
        programs = config["Brain:SandboxPrograms"];
        account = config["Brain:HostAccount"] ?? "";
        directory = config["Brain:HostDirectory"] ?? "";
        approval = config.GetValue<bool>("Sandbox:ShellApproval");
        host = new(() => Check("host", account, directory));
        sandbox = new(
            () => Check(
                "sandbox",
                Environment.UserName,
                Path.Combine(state, "brain-sandbox", "workspace")
            )
        );
        shell = new(
            () => new ExecutableTool(
                new MxcProvider(new([], []), brain: this),
                catalog.Secrets,
                30,
                new ShellTool(false, 30, Brain: true)
            )
        );
    }

    public BrainProfile Describe(string profile) => Resolve(profile).Profile;

    internal BrainLaunch Resolve(string profile) => profile switch
    {
        "host" => host.Value,
        "sandbox" => sandbox.Value,
        _ => throw new InvalidDataException("unknown_brain_profile"),
    };

    public IRegisteredTool Shell(string profile) => Describe(profile).Available
        ? shell.Value : throw new InvalidDataException("brain_shell_unavailable");

    private BrainLaunch Check(string profile, string user, string path)
    {
        var unavailable = new BrainProfile(
            profile,
            false,
            user,
            path,
            profile == "host" ? "host" : "none",
            [],
            "",
            ""
        );
        string? reason = Unavailable(profile, user);
        if (reason != null)
            return new(unavailable with { Reason = reason }, []);
        try
        {
            if (profile == "sandbox")
                PrepareSandbox();
            Mount[] mounts = profile == "sandbox" ? ProgramMounts() : [];
            BrainProfile checkedProfile = BrainDispatch.Probe(new(unavailable, mounts));
            byte[] data = JsonSerializer.SerializeToUtf8Bytes(
                new { checkedProfile, mounts, runtime = MxcRuntime.Digest() }
            );
            BrainProfile ready = checkedProfile with
            {
                Revision = Convert.ToHexStringLower(SHA256.HashData(data)),
            };
            return new(ready, mounts, checkedProfile.Revision);
        }
        catch (Exception)
        {
            BrainProfile failed = unavailable with
            {
                Reason = profile == "host"
                    ? "Check account, working directory, Bash, Python 3 and noninteractive sudo."
                    : "Check private storage, program grants, Bash, Python 3 and MXC.",
            };
            return new(failed, []);
        }
    }

    private Mount[] ProgramMounts()
    {
        if (programs == null)
            return [];
        if (!catalog.Permits("local", "environment/" + programs)
            || EnvironmentRegistry.Read(state).Environments.GetValueOrDefault(programs)
                is not { Programs: { Length: > 0 } mounts }
            || mounts.Any(m => m.Path.Contains(':')))
            throw new InvalidDataException("brain_programs_unavailable");
        return mounts;
    }

    private string? Unavailable(string profile, string user)
    {
        if (!OperatingSystem.IsLinux())
            return "The confined command transport requires Linux.";
        if (approval)
            return "Shell requires interactive approval. The coordinator cannot wait for approval.";
        if (profile == "host" && !Regex.IsMatch(user, @"\A[a-zA-Z_][a-zA-Z0-9_-]*\z"))
            return "Set brain_host_account to a non-root execution account.";
        if (user == "root")
            return "Use a non-root execution account.";
        if (profile == "sandbox" && !MxcRuntime.Supported)
            return "Install MXC prerequisites, Python 3 and bubblewrap. Enable user namespaces.";
        return null;
    }

    private void PrepareSandbox()
    {
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException();
        string root = Path.Combine(state, "brain-sandbox");
        string[] paths = [root, Path.Combine(root, "workspace"), Path.Combine(root, "home")];
        foreach (string path in paths)
        {
            const UnixFileMode access = UnixFileMode.UserRead | UnixFileMode.UserWrite
                | UnixFileMode.UserExecute;
            Directory.CreateDirectory(path, access);
            StoragePaths.ValidateDirectory(path);
            if (((int)File.GetUnixFileMode(path) & 63) != 0)
                throw new InvalidDataException("brain_directory_not_private");
        }
    }
}
