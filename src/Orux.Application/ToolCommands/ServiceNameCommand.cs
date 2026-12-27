namespace Orux.Application.ToolCommands;

internal sealed record ServiceNameCommand(string Run)
    : ICommand<string>;

internal sealed class ServiceNameHandler(LedgerToolOperations ledger)
    : ISyncCommandHandler<ServiceNameCommand, string>
{
    /// <inheritdoc />
    public Result<string> Handle(ServiceNameCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<string>.Success(ledger.InvokeServiceName(run));
    }
}
