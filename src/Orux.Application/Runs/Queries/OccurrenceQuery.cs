using static Orux.Application.Records.ExecutionRecords;

namespace Orux.Application.Runs.Queries;

/// <summary>Reads occurrence.</summary>
public sealed record OccurrenceQuery(
    string Owner,
    string Run,
    string Id)
    : IQuery<ActivityOccurrence>;

internal sealed class OccurrenceHandler(OccurrenceReader reader)
    : ISyncQueryHandler<OccurrenceQuery, ActivityOccurrence>
{
    /// <inheritdoc />
    public Result<ActivityOccurrence> Handle(
        OccurrenceQuery message,
        CancellationToken cancellation) =>
        Result<ActivityOccurrence>.Success(reader.Read(message));
}

internal sealed class OccurrenceReader(
    IRunReader runs,
    IActivityReader activities)
{
    internal ActivityOccurrence Read(OccurrenceQuery message)
    {
        runs.RequireRun(message.Owner, message.Run);
        return
            activities.Occurrence(message.Run, message.Id)
            .Select(ReadOccurrence).SingleOrDefault()
                ?? throw new ApiError(404, "unknown_occurrence");
    }
}
