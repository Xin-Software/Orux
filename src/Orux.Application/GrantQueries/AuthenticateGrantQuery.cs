using System.Security.Cryptography;
using System.Text;

namespace Orux.Application.GrantQueries;

/// <summary>Requests authenticate grant data.</summary>
public sealed record AuthenticateGrantQuery(string Bearer)
    : IQuery<string?>;

internal sealed class AuthenticateGrantHandler(
    IGrantReader grantReader,
    ILedgerReader ledgerReader)
    : IQueryHandler<AuthenticateGrantQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(AuthenticateGrantQuery message, CancellationToken cancellation)
    {
        string bearer = message.Bearer;
        lock (ledgerReader.Sync)
            return Result<string?>.Success(grantReader.ReadAuthenticateGrant(
                       SHA256.HashData(Encoding.UTF8.GetBytes(bearer)),
                       DateTimeOffset.UtcNow.ToUnixTimeSeconds()) as string);
    }
}
