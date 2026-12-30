namespace Orux.Application.ToolExecution.Commands;

internal sealed record BeginLocalCallCommand(string Run, string? ToolName)
    : ICommand<string>;

internal sealed class BeginLocalCallHandler(LocalCallAdmission localCallAdmission)
    : ISyncCommandHandler<BeginLocalCallCommand, string>
{
    /// <inheritdoc />
    public Result<string> Handle(BeginLocalCallCommand message, CancellationToken cancellation)
    {
        return Result<string>.Success(
            localCallAdmission.AdmitLocalCall(message.Run, message.ToolName));
    }
}
