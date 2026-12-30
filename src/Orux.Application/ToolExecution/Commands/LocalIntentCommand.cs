namespace Orux.Application.ToolExecution.Commands;

internal sealed record LocalIntentCommand(string Run, string Call)
    : ICommand<int>;

internal sealed class LocalIntentHandler(LocalCallAdmission localCallAdmission)
    : ISyncCommandHandler<LocalIntentCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(LocalIntentCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(localCallAdmission.DispatchLocalCall(message.Run, message.Call));
    }
}
