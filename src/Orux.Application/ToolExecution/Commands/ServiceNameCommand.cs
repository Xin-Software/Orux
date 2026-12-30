namespace Orux.Application.ToolExecution.Commands;

internal sealed record ServiceNameCommand(string Run)
    : ICommand<string>;

internal sealed class ServiceNameHandler(LocalCallAdmission localCallAdmission)
    : ISyncCommandHandler<ServiceNameCommand, string>
{
    /// <inheritdoc />
    public Result<string> Handle(ServiceNameCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<string>.Success(localCallAdmission.InvokeServiceName(run));
    }
}
