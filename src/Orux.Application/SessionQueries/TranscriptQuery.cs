using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.SessionQueries;

internal sealed record TranscriptQuery(string Owner, string Id)
    : IQuery<object>;

internal sealed class TranscriptHandler(
    IDispatchReader dispatchReader,
    ILedgerReader ledgerReader,
    LedgerSessions ledger)
    : ISyncQueryHandler<TranscriptQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(TranscriptQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            ledger.Session(message.Owner, message.Id);
            return Result<object>.Success(dispatchReader.Transcript(
                message.Id,
                message.Owner,
                BuiltInTools.Shell).Select(r =>
{
    JsonElement? result = ReadResult(r.Result);
    return new
    {
        runId = r.Id,
        memoryRevision = r.Revision is null ? 0 : r.Revision.Value,
        prompt = r.Prompt,
        hasTypedResult = result.HasValue,
        result,
        state = r.State,
        activity = JsonSerializer.Deserialize<string[]>(r.Tools),
        resultOmitted = r.Omitted,
        shellCalls = JsonSerializer.Deserialize<JsonElement>(r.Invocations),
        reason = r.Reason,
        questions = ledger.Answered(r.Id),
    };
}).ToList());
        }
    }
}
