using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerToolOperations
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
        grantData.BindCommand(
            id,
            command.WorkflowVersion,
            command.EnvironmentId,
            environment.Revision);
    }

    internal Grant? CommandParent(string version, string environment, string revision) =>
        grantData.CommandParent(
            version,
            environment,
            revision,
            DateTimeOffset.UtcNow.ToUnixTimeSeconds());

    CommandCredential? ICommandCredentials.Issue(string run, EnvironmentAccess access)
    {
        IssuedGrant? grant = commands.Send<IssueCommand, IssuedGrant?>(
            new IssueCommand(run, access)).Require();
        return grant == null ? null : new(grant.Token, () =>
            _ = commands.Send<RevokeGrantCommand, Grant>(
                new RevokeGrantCommand(null, grant.Id)).Require());
    }
}

internal sealed record IssuedGrant(string Token, string Id);
