namespace Orux.Application.GrantCommands;

/// <summary>Requests the record denial operation.</summary>
public sealed record RecordDenialCommand(string Id, string Method)
    : ICommand<Unit>;

internal sealed class RecordDenialHandler(
    LedgerStorage writer,
    GrantAuthority ledger)
    : ISyncCommandHandler<RecordDenialCommand, Unit>
{
    /// <inheritdoc />
    public Result<Unit> Handle(RecordDenialCommand message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            ledger.Audit(message.Id, "denied:" + message.Method, null);

        return Result<Unit>.Success(default);
    }
}
