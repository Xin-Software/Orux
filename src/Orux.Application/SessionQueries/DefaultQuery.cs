namespace Orux.Application.SessionQueries;

internal sealed record DefaultQuery(string Owner)
    : IQuery<string?>;

internal sealed class DefaultHandler(
    ISessionStateReader sessionReader)
    : ISyncQueryHandler<DefaultQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(DefaultQuery message, CancellationToken cancellation)
    {
        string owner = message.Owner;
        return Result<string?>.Success(
            sessionReader.GetWorkflowByOwner(owner));
    }
}
