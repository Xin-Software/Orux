namespace Orux.Application.GrantCommands;

/// <summary>Requests the check grant operation.</summary>
public sealed record CheckGrantCommand(
    string Id,
    string Operation,
    string? Resource)
    : ICommand<Unit>;

internal sealed class CheckGrantHandler(
    LedgerStorage writer,
    GrantAuthority ledger)
    : ISyncCommandHandler<CheckGrantCommand, Unit>
{
    /// <inheritdoc />
    public Result<Unit> Handle(CheckGrantCommand message, CancellationToken cancellation)
    {
        lock (writer.Sync)
        {
            ledger.AuthorizeAndAudit(message.Id, message.Operation, message.Resource);
        }

        return Result<Unit>.Success(default);
    }
}
