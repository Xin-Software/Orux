using Orux.Core;

namespace Orux.Application.ToolExecution;

internal sealed class CommandCredentials(
    ICommandBus commands) : ICommandCredentials
{
    CommandCredential? ICommandCredentials.Issue(string run, EnvironmentAccess access)
    {
        IssuedGrant? grant = commands.Send<IssueCommand, IssuedGrant?>(
            new IssueCommand(run, access)).Require();
        return grant == null ? null : new(grant.Token, () =>
            _ = commands.Send<RevokeGrantCommand, Grant>(
                new RevokeGrantCommand(null, grant.Id)).Require());
    }
}
