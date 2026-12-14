using System.Text.Json;
using Orux.Core;

namespace Orux.Tools;

internal sealed record ShellTool(bool Approval, int Maximum) : IExecutableCommand
{
    private static readonly CallValue Arguments = new(
        "object",
        new Dictionary<string, JsonElement>
        {
            { "command", JsonSerializer.SerializeToElement("string") },
        }
    );

    public string Name => BuiltInTools.Shell;
    public string Protocol => "command";
    public CallValue Input() => Arguments;
    public JsonElement? StructuredOutput => null;
    public (string Revision, ProgramIdentity? Identity) Identify(string runtime) => (runtime, null);
    public Executable Bind(JsonElement input) => Command(input.GetProperty("command").GetString()!);
    public string Description =>
        $"Run {MxcRuntime.Shell} on {MxcRuntime.Platform} in the selected workspace "
        + "or private home. Use pwd for the working directory and python -m orux "
        + $"--help. Deadline depends on the selected environment (up to {Maximum}s). "
        + "Use assigned callable workflows for delegation. Never start Orux from Shell.";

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
