using System.Text.Json;
using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record ModelInvocationsQuery(
    string Owner,
    string Run,
    string? After,
    int Limit)
    : IQuery<RecordPage<ModelInvocationRecord>>;

internal sealed class ModelInvocationsHandler(
    UsageTables usageTables,
    LedgerStorage writer,
    LedgerExecutionRecords ledger)
    : IQueryHandler<ModelInvocationsQuery, RecordPage<ModelInvocationRecord>>
{
    /// <inheritdoc />
    public Result<RecordPage<ModelInvocationRecord>> Handle(
        ModelInvocationsQuery message,
        CancellationToken cancellation)
    {
        int limit = message.Limit;
        lock (writer.Sync)
        {
            long cursor = ledger.RecordCursor(message.Owner, message.Run, message.After, limit);
            List<ModelInvocationRecord> rows =
                usageTables.Attempts.ModelInvocations(message.Run, cursor, limit + 1)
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
            return Result<RecordPage<ModelInvocationRecord>>.Success(
                new(rows.Take(limit).ToArray(), rows.Count > limit ? rows[limit - 1].Id : null));
        }
    }
}
