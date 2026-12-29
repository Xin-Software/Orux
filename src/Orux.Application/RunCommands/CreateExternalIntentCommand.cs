using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.RunCommands;

internal sealed record CreateExternalIntentCommand(
    string Run,
    string Revision)
    : ICommand<string>;

internal sealed class CreateExternalIntentHandler(
    IDispatchStore dispatchStore,
    IExecutionChanges changes)
    : ISyncCommandHandler<CreateExternalIntentCommand, string>
{
    /// <inheritdoc />
    public Result<string> Handle(
        CreateExternalIntentCommand message,
        CancellationToken cancellation)
    {
        string key = Guid.NewGuid().ToString("N");
        if (!dispatchStore.TryCreateIntent(
            message.Run,
            key,
            message.Revision,
            Now()))
            throw new InvalidOperationException("ambiguous_external_create");

        changes.Changed(message.Run);
        return Result<string>.Success(key);
    }
}
