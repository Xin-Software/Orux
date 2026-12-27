using System.Security.Cryptography;
using System.Text;

namespace Orux.Application.GrantQueries;

/// <summary>Requests authenticate grant data.</summary>
public sealed record AuthenticateGrantQuery(string Bearer)
    : IQuery<string?>;

internal sealed class AuthenticateGrantHandler(
    IGrantReader grantReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<AuthenticateGrantQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(AuthenticateGrantQuery message, CancellationToken cancellation)
    {
        string bearer = message.Bearer;
        lock (ledgerReader.Sync)
            return Result<string?>.Success(grantReader.Authenticate(
                       SHA256.HashData(Encoding.UTF8.GetBytes(bearer)),
                       DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
    }
}
