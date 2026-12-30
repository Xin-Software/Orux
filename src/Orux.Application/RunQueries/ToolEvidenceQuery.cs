using System.Text.Json;
using Orux.Core;

namespace Orux.Application.RunQueries;

/// <summary>Reads tool evidence.</summary>
public sealed record ToolEvidenceQuery(
    string Owner,
    string Run,
    string Invocation)
    : IQuery<ToolValueEvidence>;

internal sealed class ToolEvidenceHandler(ToolEvidenceReader reader)
    : ISyncQueryHandler<ToolEvidenceQuery, ToolValueEvidence>
{
    /// <inheritdoc />
    public Result<ToolValueEvidence> Handle(
        ToolEvidenceQuery message,
        CancellationToken cancellation) =>
        Result<ToolValueEvidence>.Success(reader.Read(message));
}

internal sealed class ToolEvidenceReader(
    IRunReader runs,
    IDispatchReader dispatchReader)
{
    internal ToolValueEvidence Read(ToolEvidenceQuery message)
    {
        runs.RequireRun(message.Owner, message.Run);
        return
            dispatchReader.ToolEvidence(message.Run, message.Invocation)
            .Select(r => new ToolValueEvidence(
                message.Invocation,
                r.EvidenceAvailability,
                r.Result is null ? null : JsonSerializer.Deserialize<JsonElement>(
                    r.Result!))).SingleOrDefault() ?? throw new ApiError(
                        404,
                        "unknown_tool_invocation");
    }
}
