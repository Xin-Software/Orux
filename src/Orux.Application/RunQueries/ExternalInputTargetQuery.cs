using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record ExternalInputTargetQuery(
    string Run,
    string Revision)
    : IQuery<string>;

internal sealed class ExternalInputTargetHandler(
    IDispatchReader dispatchReader,
    ILedgerReader ledgerReader)
    : IQueryHandler<ExternalInputTargetQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(ExternalInputTargetQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<string>.Success(dispatchReader.ReadExternalInputTarget(
                message.Run,
                message.Revision) as string
                ?? throw new ApiError(409, "external_input_unavailable"));
    }
}
