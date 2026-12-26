using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.RunCommands;

internal sealed record CreateExternalIntentCommand(
    string Run,
    string Revision)
    : ICommand<string>;

internal sealed class CreateExternalIntentHandler(
    DispatchTables dispatchTables,
    LedgerStorage writer)
    : ICommandHandler<CreateExternalIntentCommand, string>
{
    /// <inheritdoc />
    public Result<string> Handle(
        CreateExternalIntentCommand message,
        CancellationToken cancellation)
    {
        string key = Guid.NewGuid().ToString("N");
        if (dispatchTables.External.InsertCreateExternalIntent(
            message.Run,
            key,
            message.Revision,
            Now()) != 1)
            throw new InvalidOperationException("ambiguous_external_create");

        writer.Changed(message.Run);
        return Result<string>.Success(key);
    }
}
