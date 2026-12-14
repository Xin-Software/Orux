using System.Text.Json;
using Orux.Core;

namespace Orux.Tools;

internal sealed class ShellTool : GovernedTool
{
    private static readonly CallValue Arguments = new(
        "object",
        new Dictionary<string, JsonElement>
        {
            { "command", JsonSerializer.SerializeToElement("string") },
        }
    );
    private readonly MxcProvider provider;
    protected override CallValue Input => Arguments;
    public override ToolDescriptor Descriptor { get; }
    public override Resource Resource { get; }

    internal ShellTool(
        MxcProvider provider,
        ProtectedValues secrets,
        bool approval,
        int maximum
    )
        : base(secrets)
    {
        this.provider = provider;
        Descriptor = new(
            "shell",
            "1",
            "process",
            "mxc",
            Arguments.ToolParameters(),
            ProcessObservation.Schema,
            "command",
            "environment",
            "none",
            maximum,
            approval
        );
        Resource = new(
            "tool",
            "shell",
            1,
            MxcRuntime.Digest(approval),
            $"Run {MxcRuntime.Shell} on {MxcRuntime.Platform} in the selected workspace "
                + "or private home. Use pwd for the working directory and python -m xeris "
                + $"--help. Deadline depends on the selected environment (up to {maximum}s). "
                + "Use assigned callable workflows for delegation. Never start Orux from Shell."
        )
        {
            Capabilities = Descriptor,
        };
    }

    protected override async Task<string> Dispatch(
        JsonElement args,
        string run,
        IToolOperations ledger,
        string call,
        CancellationToken cancellation
    )
    {
        Executable program = Command(args.GetProperty("command").GetString()!);
        ProcessObservation observation = await provider.Dispatch(
            program,
            this,
            ledger,
            run,
            call,
            cancellation
        );
        return observation.Result(ledger, run, call);
    }

    internal static Executable Command(string command)
    {
        if (command.Contains('\0'))
            throw new InvalidDataException("invalid_command");
        if (MxcRuntime.Windows)
            return new(
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.System),
                    "WindowsPowerShell",
                    "v1.0",
                    "powershell.exe"
                ),
                "-NoLogo",
                "-NonInteractive",
                "-NoProfile",
                "-Command",
                command
            );
        return new(
            "/usr/bin/bash",
            "--noprofile",
            "--norc",
            "-c",
            "python() { /usr/bin/python3 \"$@\"; }; export -f python\n" + command
        );
    }
}
