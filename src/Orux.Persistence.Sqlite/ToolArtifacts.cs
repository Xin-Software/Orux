using Orux.Core;
using System.Text;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ToolCommands
{
    /// <summary>Stores tool output as an artifact associated with the local call.</summary>
    public string StoreToolArtifact(string run, string call, string text) => writer.Write(
        () =>
    {
        Catalog.Secrets.Reject(text);
        int size = Encoding.UTF8.GetByteCount(text);
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string root = writer.BudgetRoot(run);
        writer.Dispatch.ToolArtifacts.DeleteStoreToolArtifact(now);
        if (size > 131072 || Convert.ToInt64(
            writer.Dispatch.ToolArtifacts.ReadStoreToolArtifactCoalesce(root)) + size > 524288 ||
            Convert.ToInt64(
                writer.Dispatch.ToolArtifacts.ReadStoreToolArtifact()) + size > 4194304)
            throw new InvalidOperationException("artifact_quota");
        if (writer.Dispatch.ToolArtifacts.InsertStoreToolArtifact(
                call,
                run,
                root,
                now + 86400,
                text,
                size) != 1)
            throw new InvalidOperationException(
                    "unknown_tool_call");
        writer.Changed(run);
        return call;
    });

    /// <summary>Lists unexpired tool artifacts visible to the run owner.</summary>
    public object ToolArtifacts(string owner, string run)
    {
        lock (writer.Sync)
        {
            Runs.Get(owner, run);
            return writer.Dispatch.ToolArtifacts.ToolArtifacts(
                       run,
                       DateTimeOffset.UtcNow.ToUnixTimeSeconds()).Select(r =>
                           new
                           {
                               id = r.Id,
                               bytes = r.Size,
                               expires = DateTimeOffset.FromUnixTimeSeconds(
                               r.Expires)
                           }).ToList();
        }
    }

    /// <summary>Reads a bounded slice of a tool artifact.</summary>
    public string ReadToolArtifact(string run, string id, int offset)
    {
        lock (writer.Sync)
            return System.Text.Json.JsonSerializer.Serialize(ArtifactPage(run, id, offset, 512));
    }

    /// <summary>Reads a page from an unexpired tool artifact visible to the owner.</summary>
    public object ToolArtifact(string owner, string run, string id, long offset)
    {
        lock (writer.Sync)
        {
            Runs.Get(owner, run);
            return ArtifactPage(run, id, offset, 4096);
        }
    }

    private object ArtifactPage(string run, string id, long offset, int limit)
    {
        if (offset is < 0 or > 131072)
            throw new ApiError(422, "invalid_artifact_offset");
        return writer.Dispatch.ToolArtifacts.ArtifactPage(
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
}
