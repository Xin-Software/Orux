using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record ExternalStatusQuery(string Owner, string Run)
    : IQuery<object>;

internal sealed class ExternalStatusHandler(
    IRunReader runs,
    IDispatchReader dispatchReader)
    : ISyncQueryHandler<ExternalStatusQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ExternalStatusQuery message, CancellationToken cancellation)
    {
        runs.RequireRun(message.Owner, message.Run);
        return Result<object>.Success(
            dispatchReader.ExternalStatus(message.Run).Select(r => (object)new
            {
                externalId = r.Remote,
                contractRevision = r.Revision,
                polls = r.Polls,
                humanOnlyCheckpoint = r.Checkpoint,
                historyComplete = false
            }).SingleOrDefault() ?? throw new ApiError(404, "unknown_external_operation"));
    }
}
