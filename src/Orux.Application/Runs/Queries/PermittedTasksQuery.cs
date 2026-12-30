namespace Orux.Application.Runs.Queries;

/// <summary>Requests permitted tasks data.</summary>
public sealed record PermittedTasksQuery(long Offset)
    : IQuery<object>;

internal sealed class PermittedTasksHandler(
    IBrainReader brainReader)
    : ISyncQueryHandler<PermittedTasksQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(PermittedTasksQuery message, CancellationToken cancellation)
    {
        long offset = message.Offset;
        return Result<object>.Success(
            DelegatedTasks.Permits(brainReader, brainReader.RequireBrain().Active.Version, offset));
    }
}
