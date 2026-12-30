using Orux.Application.Ports;
using Orux.Application.Resources;
using Orux.Application.Workflows;
using System.Text.Json;

namespace Orux.Tools;

internal interface IExecutableCommand
{
    string Name { get; }
    string Description { get; }
    string Protocol { get; }
    bool Approval { get; }
    CallValue Input();
    Executable Bind(JsonElement input);
    JsonElement? StructuredOutput { get; }
    (string Revision, ProgramIdentity? Identity) Identify(string runtime);
}

internal sealed class ExecutableTool : GovernedTool
{
    private readonly ProtectedValues protection;
    private readonly ProgramIdentity? identity;
    private readonly bool structured;
    private readonly MxcProvider provider;
    private readonly IExecutableCommand command;
    protected override CallValue Input { get; }
    public override ToolDescriptor Descriptor { get; }
    public override Resource Resource { get; }

    internal ExecutableTool(
        MxcProvider provider,
        ProtectedValues secrets,
        int maximum,
        IExecutableCommand command) : base(secrets)
    {
        protection = secrets;
        this.provider = provider;
        this.command = command;
        Input = command.Input();
        (string revision, identity) = Identify();
        JsonElement? output = command.StructuredOutput;
        structured = output.HasValue;
        Descriptor = new(
            command.Name,
            "1",
            "process",
            "mxc",
            Input.ToolParameters(),
            output ?? ProcessObservation.Schema,
            command.Protocol,
            "environment",
            "environment",
            maximum,
            command.Approval);
        Resource = new(
            "tool",
            command.Name,
            1,
            revision,
            command.Description)
        {
            Capabilities = Descriptor,
        };
    }

    private (string Revision, ProgramIdentity? Identity) Identify() =>
        command.Identify(MxcRuntime.Digest(command.Approval));

    internal string Revision()
    {
        try
        {
            return Identify().Revision;
        }
        catch (InvalidDataException)
        {
            throw ValueSchema.Error(command.Name, "Executable missing or inaccessible.");
        }
    }

    private protected override void ValidateArguments(JsonElement arguments) =>
        _ = command.Bind(arguments);

    protected override async Task<string> Dispatch(
        JsonElement args,
        string run,
        IToolOperations ledger,
        string call,
        CancellationToken cancellation)
    {
        bool isShell = command is ShellTool;
        using ShellPreview? preview = isShell
            ? new ShellPreview(ledger.Previews, protection, run, call, args)
            : null;
        Executable program = command.Bind(args) with
        {
            Identity = identity,
            Preview = preview,
            IsShell = isShell,
        };
        ProcessObservation observation = await provider.Dispatch(
            program,
            this,
            ledger,
            run,
            call,
            cancellation);
        if (!structured)
            return program.Variables.Redact(observation).Result(ledger, run, call);
        if (observation.ExitCode != 0)
            throw ValueSchema.Error(
                command.Name,
                $"Executable exited with code {observation.ExitCode}. "
                    + "Check the program and its dependencies in the selected environment.");
        if (!observation.StdoutValidUtf8)
            throw new InvalidDataException("Expected UTF-8 JSON on standard output.")
            {
                Data = { ["orux.diagnostic"] = "tool_output" },
            };
        return program.Variables.RedactJson(observation.Stdout, ReadOutput);
    }
}
