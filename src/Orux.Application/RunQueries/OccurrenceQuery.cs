using static Orux.Application.Records.ExecutionRecords;
using Orux.Core;

namespace Orux.Application.RunQueries;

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
    IExecutionReader executionReader)
{
    internal ActivityOccurrence Read(OccurrenceQuery message)
    {
        runs.RequireRun(message.Owner, message.Run);
        return
            executionReader.Occurrence(message.Run, message.Id)
            .Select(ReadOccurrence).SingleOrDefault()
                ?? throw new ApiError(404, "unknown_occurrence");
    }
}
