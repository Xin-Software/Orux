using System.Text.Json;
using Orux.Core;
namespace Orux.Application.ResourceQueries;

/// <summary>Reads model evidence.</summary>
public sealed record ModelEvidenceQuery(
    string Owner,
    string Run,
    string Attempt,
    string Direction) : IQuery<ModelValueEvidence>;

internal sealed class ModelEvidenceHandler(
    IUsageReader usageReader,
    IRunReader runs)
    : ISyncQueryHandler<ModelEvidenceQuery, ModelValueEvidence>
{
    /// <inheritdoc />
    public Result<ModelValueEvidence> Handle(
        ModelEvidenceQuery request,
        CancellationToken cancellation) =>
        Result<ModelValueEvidence>.Success(
            HasModelEvidence(
                request.Owner,
                request.Run,
                request.Attempt,
                request.Direction));

    private ModelValueEvidence HasModelEvidence(
        string owner,
        string run,
        string attempt,
        string direction)
    {
        if (direction is not ("request" or "response"))
            throw new ApiError(422, "invalid_evidence_reference");
        runs.RequireRun(owner, run);
        if (!usageReader.HasModelEvidence(run, attempt))
            throw new ApiError(404, "unknown_model_invocation");
        return usageReader.ModelEvidence(attempt, direction)
            .Select(r => new ModelValueEvidence(
                attempt,
                direction,
                r.Availability,
                r.Parts is null ? null : JsonSerializer.Deserialize<JsonElement>(
r.Parts!))).SingleOrDefault() ?? new(attempt, direction, "unavailable", null);
    }
}
