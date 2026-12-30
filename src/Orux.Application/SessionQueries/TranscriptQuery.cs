using System.Text.Json;
using Orux.Core;
using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.SessionQueries;

/// <summary>Reads transcript.</summary>
public sealed record TranscriptQuery(string Owner, string Id)
    : IQuery<object>;

internal sealed class TranscriptHandler(
    Catalog catalog,
    ISessionStateReader sessions,
    IDispatchReader dispatchReader,
    SessionsReader ledger)
    : ISyncQueryHandler<TranscriptQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(TranscriptQuery message, CancellationToken cancellation)
    {
        sessions.RequireSession(catalog, message.Owner, message.Id);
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
