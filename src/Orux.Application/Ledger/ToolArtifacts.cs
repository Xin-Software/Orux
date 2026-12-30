using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerToolOperations
{
    /// <summary>Stores tool output as an artifact associated with the local call.</summary>
    public string StoreToolArtifact(string run, string call, string text) =>
        commands.Send<StoreToolArtifactCommand, string>(
            new StoreToolArtifactCommand(run, call, text)).Require();

    /// <summary>Lists unexpired tool artifacts visible to the run owner.</summary>
    public object ToolArtifacts(string owner, string run) =>
        queries.Get<ToolArtifactsQuery, object>(
            new ToolArtifactsQuery(owner, run)).Require();

    /// <summary>Reads a bounded slice of a tool artifact.</summary>
    public string ReadToolArtifact(string run, string id, int offset) =>
        queries.Get<ReadToolArtifactQuery, string>(
            new ReadToolArtifactQuery(run, id, offset)).Require();

    /// <summary>Reads a page from an unexpired tool artifact visible to the owner.</summary>
    public object ToolArtifact(string owner, string run, string id, long offset) =>
        queries.Get<ToolArtifactQuery, object>(
            new ToolArtifactQuery(owner, run, id, offset)).Require();

    internal object ArtifactPage(string run, string id, long offset, int limit)
    {
        if (offset is < 0 or > 131072)
            throw new ApiError(422, "invalid_artifact_offset");
        return dispatchData.ArtifactPage(
                   run,
                   id,
                   DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                   offset,
                   limit).Select(r => new
                   {
                       id,
                       offset,
                       text = r.Content,
                       characters = r.Length,
                       more = offset + limit < r.Length
                   }).SingleOrDefault() ?? throw new ApiError(
                       404,
                       "unknown_artifact");
    }

    object IToolOperationsProjection.ArtifactPage(string run, string id, long offset, int limit) =>
        ArtifactPage(run, id, offset, limit);
}
