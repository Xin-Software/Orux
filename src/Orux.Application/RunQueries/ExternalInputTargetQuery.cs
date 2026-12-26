using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record ExternalInputTargetQuery(
    string Run,
    string Revision)
    : IQuery<string>;

internal sealed class ExternalInputTargetHandler(
    DispatchTables dispatchTables,
    LedgerStorage writer)
    : IQueryHandler<ExternalInputTargetQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(ExternalInputTargetQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<string>.Success(dispatchTables.External.ReadExternalInputTarget(
                message.Run,
                message.Revision) as string
                ?? throw new ApiError(409, "external_input_unavailable"));
    }
}
