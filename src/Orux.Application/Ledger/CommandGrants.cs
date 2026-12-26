using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerToolOperations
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

internal sealed record IssuedGrant(string Token, string Id);
