using System.Text.Json;
using Orux.Core;

namespace Orux.Tools;

internal interface IExecutableCommand
{
    string Name { get; }
    string Description { get; }
    string Protocol { get; }
    bool Approval { get; }
    CallValue Input();
    Executable Bind(JsonElement input);
    string Revision(string runtime);
}

internal sealed class ExecutableTool : GovernedTool
{
    private readonly MxcProvider provider;
    private readonly IExecutableCommand command;
    protected override CallValue Input { get; }
    public override ToolDescriptor Descriptor { get; }
    public override Resource Resource { get; }

    internal ExecutableTool(
        MxcProvider provider,
        ProtectedValues secrets,
        int maximum,
        IExecutableCommand command
    ) : base(secrets)
    {
        this.provider = provider;
        this.command = command;
        Input = command.Input();
        Descriptor = new(
            command.Name,
            "1",
            "process",
            "mxc",
            Input.ToolParameters(),
            ProcessObservation.Schema,
            command.Protocol,
            "environment",
            "none",
            maximum,
            command.Approval
        );
        Resource = new(
            "tool",
            command.Name,
            1,
            Revision(),
            command.Description
        )
        {
            Capabilities = Descriptor,
        };
    }

    internal string Revision() => command.Revision(MxcRuntime.Digest(command.Approval));

    private protected override void ValidateArguments(JsonElement arguments) =>
        _ = command.Bind(arguments);

    protected override async Task<string> Dispatch(
        JsonElement args,
        string run,
        IToolOperations ledger,
        string call,
        CancellationToken cancellation
    )
    {
        ProcessObservation observation = await provider.Dispatch(
            command.Bind(args),
            this,
            ledger,
            run,
            call,
            cancellation
        );
        return observation.Result(ledger, run, call);
    }
}
