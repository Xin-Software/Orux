using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record ExternalInputTargetQuery(
    string Run,
    string Revision)
    : IQuery<string>;

internal sealed class ExternalInputTargetHandler(
    IDispatchReader dispatchReader)
    : ISyncQueryHandler<ExternalInputTargetQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(ExternalInputTargetQuery message, CancellationToken cancellation)
    {
        return Result<string>.Success(dispatchReader.ReadExternalInputTarget(
            message.Run,
            message.Revision)
            ?? throw new ApiError(409, "external_input_unavailable"));
    }
}
