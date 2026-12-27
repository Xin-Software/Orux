using Orux.Core;

namespace Orux.Application.ToolCommands;

internal sealed record PublishEnvironmentsCommand(
    ExecutionResources Next,
    string Revision)
    : ICommand<int>;

internal sealed class PublishEnvironmentsHandler(GrantAuthority ledger)
    : ISyncCommandHandler<PublishEnvironmentsCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(PublishEnvironmentsCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(ledger.RecordEnvironments(message.Next, message.Revision));
    }
}
