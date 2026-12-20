using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore : ICommandCredentials
{
    private void BindCommand(string id, CommandBinding command)
    {
        Resource? environment = Catalog.Resources.SingleOrDefault(
            r => r.Type == "environment" && r.Id == command.EnvironmentId
        );
        if (environment?.Capabilities is not EnvironmentPolicy { Provider: "mxc" }
            || Catalog.DesignFor(command.WorkflowVersion) == null)
            throw new ApiError(422, "invalid_command_grant");
        if (CommandParent(command.WorkflowVersion, command.EnvironmentId, environment.Revision)
            != null)
            throw new ApiError(409, "command_grant_exists");
        writer.Exec(
            "INSERT INTO command_grants VALUES($0,$1,$2,$3)",
            id,
            command.WorkflowVersion,
            command.EnvironmentId,
            environment.Revision
        );
    }

    private Grant? CommandParent(string version, string environment, string revision) =>
        writer.Rows(
            GrantColumns + """
            WHERE workflow=$0 AND environment=$1 AND revision=$2 AND revoked=0 AND expires>$3
            """,
            ReadGrant,
            version,
            environment,
            revision,
            DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        ).SingleOrDefault();

    CommandCredential? ICommandCredentials.Issue(string run, EnvironmentAccess access) =>
        writer.Write<CommandCredential?>(
            () =>
            {
                // A delegated or scoped run must never acquire the operator's authority.
                string? version = writer.Scalar(
                    """
                    SELECT version FROM runs WHERE id=$0
                    AND id NOT IN (SELECT child FROM invocations)
                    AND id NOT IN (SELECT run FROM grant_runs)
                    """,
                    run
                ) as string;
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
                        DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 60
                    ),
                    Command = null,
                };
                string token = StoreGrant(child)!;
                Audit(parent.Id, "command/issue", run);
                return new(token, () => ManageGrant(null, "token/revoke", child.Id));
            }
        );
}
