using Orux.Application;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteToolOperations
{
    internal void BindCommand(string id, CommandBinding command)
    {
        Resource? environment = Catalog.Access.Find("environment", command.EnvironmentId);
        if (environment?.Capabilities is not EnvironmentPolicy { Provider: "mxc" }
            || Catalog.DesignFor(command.WorkflowVersion) == null)
            throw new ApiError(422, "invalid_command_grant");
        if (CommandParent(command.WorkflowVersion, command.EnvironmentId, environment.Revision)
            != null)
            throw new ApiError(409, "command_grant_exists");
        writer.Grant.CommandGrants.InsertBindCommand(
            id,
            command.WorkflowVersion,
            command.EnvironmentId,
            environment.Revision);
    }

    internal Grant? CommandParent(string version, string environment, string revision) =>
        writer.Grant.BearerGrants.CommandParent(
            version,
            environment,
            revision,
            DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            .Select(GrantStore.ReadGrant).SingleOrDefault();

    CommandCredential? ICommandCredentials.Issue(string run, EnvironmentAccess access)
    {
        IssuedGrant? grant = writer.Commands.Send<IssueCommand, IssuedGrant?>(
            new IssueCommand(run, access)).Value;
        return grant == null ? null : new(grant.Token, () =>
            _ = writer.Commands.Send<RevokeGrantCommand, Grant>(
                new RevokeGrantCommand(null, grant.Id)).Value);
    }
}

internal sealed record IssueCommand(string Run, EnvironmentAccess Access)
    : ICommand<IssuedGrant?>;

internal sealed class IssueHandler(
    SqliteWriteContext writer,
    GrantAuthority Access,
    SqliteToolOperations ledger)
    : CommandHandler<IssueCommand, IssuedGrant?>
{
    /// <inheritdoc />
    protected override IssuedGrant? Execute(IssueCommand message)
    {
        // A delegated or scoped run must never acquire the operator's authority.
        string? version = writer.Execution.Runs.ReadIssue(message.Run) as string;
        if (version == null ||
            ledger.CommandParent(
                version,
                message.Access.Environment,
                message.Access.Revision) is not { } parent)
            return null;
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
        return new(token, child.Id);
    }
}

internal sealed record IssuedGrant(string Token, string Id);
