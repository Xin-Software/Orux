using Orux.Core;
using System.Text.Json;

namespace Orux.Application.RunQueries;

/// <summary>Reads model invocations.</summary>
public sealed record ModelInvocationsQuery(
    string Owner,
    string Run,
    string? After,
    int Limit)
    : IQuery<RecordPage<ModelInvocationRecord>>;

internal sealed class ModelInvocationsHandler(ModelInvocationsReader reader)
    : ISyncQueryHandler<ModelInvocationsQuery, RecordPage<ModelInvocationRecord>>
{
    /// <inheritdoc />
    public Result<RecordPage<ModelInvocationRecord>> Handle(
        ModelInvocationsQuery message,
        CancellationToken cancellation) =>
        Result<RecordPage<ModelInvocationRecord>>.Success(reader.Read(message));
}

internal sealed class ModelInvocationsReader(
    IUsageReader usageReader,
    IRunReader runs)
{
    internal RecordPage<ModelInvocationRecord> Read(ModelInvocationsQuery message)
    {
        int limit = message.Limit;
        long cursor = RecordCursor(message.Owner, message.Run, message.After, limit);
        List<ModelInvocationRecord> rows =
            usageReader.ModelInvocations(message.Run, cursor, limit + 1)
                .Select(r => new ModelInvocationRecord(
                    r.Id,
                    r.Run,
                    r.Visit,
                    r.Block,
                    r.State,
                    r.Started,
                    r.Settled,
                    r.Provider,
                    r.Model,
                    r.InputCap,
                    r.OutputCap,
                    r.Input,
                    r.Output,
                    r.Cached,
                    r.Reasoning,
                    r.Duration,
                    r.Finish,
                    r.Availability ?? "unavailable",
                    r.OutputAvailability ?? "unavailable")
                {
                    OutputLimitSource = r.Source,
                    PrefixComparison = r.Previous is null ? null : new PromptComparison(
                        r.Previous!,
                        r.Section,
                        r.Bytes),
                    PriceVersion = r.Price,
                    Sections = r.Report is null
                        ? null
                        : JsonSerializer.Deserialize<SectionReport>(
                            r.Report!),
                    CacheWrites = r.Total is null ? null : new CacheWrites(
                        r.Total.Value,
                        r.Brief,
                        r.Extended),
                }).ToList();
        return
            new(rows.Take(limit).ToArray(), rows.Count > limit ? rows[limit - 1].Id : null);
    }

    private long RecordCursor(
        string owner,
        string run,
        string? after,
        int limit)
    {
        runs.RequireRun(owner, run);
        if (limit is < 1 or > 100 || after?.Length > 128)
            throw new ApiError(
                422,
                "invalid_record_page");
        return after == null ? 0 : Convert.ToInt64(
            usageReader.FindCursor(run, after)
            ?? throw new ApiError(422, "invalid_record_cursor"));
    }
}
