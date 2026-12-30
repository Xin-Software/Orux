using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerToolOperations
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

internal sealed record IssuedGrant(string Token, string Id);
