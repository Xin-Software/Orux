using System.Security.Cryptography;
using System.Text;

namespace Orux.Application.Access.Queries;

/// <summary>Requests authenticate grant data.</summary>
public sealed record AuthenticateGrantQuery(string Bearer)
    : IQuery<string?>;

internal sealed class AuthenticateGrantHandler(
    IGrantReader grantReader)
    : ISyncQueryHandler<AuthenticateGrantQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(AuthenticateGrantQuery message, CancellationToken cancellation)
    {
        string bearer = message.Bearer;
        return Result<string?>.Success(grantReader.Authenticate(
                   SHA256.HashData(Encoding.UTF8.GetBytes(bearer)),
                   DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
    }
}
