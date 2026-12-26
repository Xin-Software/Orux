using Orux.Core;

namespace Orux.Application.GrantCommands;

internal sealed record IssueCommand(string Run, EnvironmentAccess Access)
    : ICommand<IssuedGrant?>;

internal sealed class IssueHandler(
    ExecutionTables executionTables,
    GrantAuthority Access,
    LedgerToolOperations ledger)
    : ICommandHandler<IssueCommand, IssuedGrant?>
{
    /// <inheritdoc />
    public Result<IssuedGrant?> Handle(IssueCommand message, CancellationToken cancellation)
    {
        // A delegated or scoped run must never acquire the operator's authority.
        string? version = executionTables.Runs.ReadIssue(message.Run) as string;
        if (version == null ||
            ledger.CommandParent(
                version,
                message.Access.Environment,
                message.Access.Revision) is not { } parent)
            return Result<IssuedGrant?>.Success(null);
        Grant child = parent with
        {
            Id = Guid.NewGuid().ToString("N"),
            ParentId = parent.Id,
            Depth = parent.Depth + 1,
            ExpiresAt = Math.Min(
                parent.ExpiresAt,
                DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 60),
            Command = null,
        };
        string token = Access.StoreGrant(child)!;
        Access.Audit(parent.Id, "command/issue", message.Run);
        return Result<IssuedGrant?>.Success(new(token, child.Id));
    }
}
