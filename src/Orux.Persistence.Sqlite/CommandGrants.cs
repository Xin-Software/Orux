using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ToolCommands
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

    private Grant? CommandParent(string version, string environment, string revision) =>
        writer.Grant.BearerGrants.CommandParent(
            version,
            environment,
            revision,
            DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            .Select(GrantStore.ReadGrant).SingleOrDefault();

    CommandCredential? ICommandCredentials.Issue(string run, EnvironmentAccess access) =>
        writer.Write<CommandCredential?>(
            () =>
            {
                // A delegated or scoped run must never acquire the operator's authority.
                string? version = writer.Execution.Runs.ReadIssue(run) as string;
                if (version == null ||
                    CommandParent(version, access.Environment, access.Revision) is not { } parent)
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
                Access.Audit(parent.Id, "command/issue", run);
                return new(token, () => Access.ManageGrant(null, "token/revoke", child.Id));
            });
}
