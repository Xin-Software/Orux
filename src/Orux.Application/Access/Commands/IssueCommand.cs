namespace Orux.Application.Access.Commands;

internal sealed record IssueCommand(string Run, EnvironmentAccess Access)
    : ICommand<IssuedGrant?>;

internal sealed class IssueHandler(
    IRunMetadataReader metadata,
    GrantAuthority Access,
    CommandGrants commandGrants)
    : ISyncCommandHandler<IssueCommand, IssuedGrant?>
{
    /// <inheritdoc />
    public Result<IssuedGrant?> Handle(IssueCommand message, CancellationToken cancellation)
    {
        // A delegated or scoped run must never acquire the operator's authority.
        string? version = metadata.RootWorkflowVersion(message.Run);
        if (version == null ||
            commandGrants.CommandParent(
                version,
                message.Access.Environment,
                message.Access.Revision) is not { } parent)
            return Result<IssuedGrant?>.Success(null);
        Grant child = parent with
        {
            Id = Guid.NewGuid().ToString("N"),
            ParentId = parent.Id,
            Depth = parent.Depth + 1,
            ExpiresAt = GrantAuthority.Authority(parent).CredentialExpiry(
                DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
            Command = null,
        };
        string token = Access.StoreGrant(child)!;
        Access.Audit(parent.Id, "command/issue", message.Run);
        return Result<IssuedGrant?>.Success(new(token, child.Id));
    }
}
