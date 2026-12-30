using static Orux.Application.Records.ExecutionRecords;
using Orux.Core;
namespace Orux.Application.RunQueries;

/// <summary>Reads occurrences.</summary>
public sealed record OccurrencesQuery(
    string Owner,
    string Run,
    string? After = null,
    int Limit = 50) : IQuery<RecordPage<ActivityOccurrence>>;

internal sealed class OccurrencesHandler(OccurrencesReader reader)
    : ISyncQueryHandler<OccurrencesQuery, RecordPage<ActivityOccurrence>>
{
    /// <inheritdoc />
    public Result<RecordPage<ActivityOccurrence>> Handle(
        OccurrencesQuery request,
        CancellationToken cancellation) =>
        Result<RecordPage<ActivityOccurrence>>.Success(reader.Read(request));
}

internal sealed class OccurrencesReader(
    IExecutionReader executionReader, IRunReader runs)
{
    internal RecordPage<ActivityOccurrence> Read(OccurrencesQuery request) =>

            ReadOccurrences(request.Owner, request.Run, request.After, request.Limit);

    private RecordPage<ActivityOccurrence> ReadOccurrences(
        string owner,
        string run,
        string? after = null,
        int limit = 50)
    {
        if (limit is < 1 or > 100 || after?.Length > 128)
            throw new ApiError(
                422,
                "invalid_record_page");
        runs.RequireRun(owner, run);
        long cursor = after == null ? 0L : Convert.ToInt64(
            executionReader.ReadOccurrences(run, after)
            ?? throw new ApiError(422, "invalid_record_cursor"));
        List<ActivityOccurrence> rows = executionReader.Occurrences(
                            run,
                            cursor,
                            limit + 1).Select(ReadOccurrence).ToList();
        return new(rows.Take(limit).ToArray(), rows.Count > limit ? rows[limit - 1].Id : null);
    }
}
