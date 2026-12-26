using Orux.Application;
using Orux.Core;
using System.Text;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteToolOperations
{
    /// <summary>Stores tool output as an artifact associated with the local call.</summary>
    public string StoreToolArtifact(string run, string call, string text) =>
        writer.Commands.Send<StoreToolArtifactCommand, string>(
            new StoreToolArtifactCommand(run, call, text)).Value;

    /// <summary>Lists unexpired tool artifacts visible to the run owner.</summary>
    public object ToolArtifacts(string owner, string run) =>
        writer.Queries.Get<ToolArtifactsQuery, object>(
            new ToolArtifactsQuery(owner, run)).Value;

    /// <summary>Reads a bounded slice of a tool artifact.</summary>
    public string ReadToolArtifact(string run, string id, int offset) =>
        writer.Queries.Get<ReadToolArtifactQuery, string>(
            new ReadToolArtifactQuery(run, id, offset)).Value;

    /// <summary>Reads a page from an unexpired tool artifact visible to the owner.</summary>
    public object ToolArtifact(string owner, string run, string id, long offset) =>
        writer.Queries.Get<ToolArtifactQuery, object>(
            new ToolArtifactQuery(owner, run, id, offset)).Value;

    internal object ArtifactPage(string run, string id, long offset, int limit)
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

internal sealed record StoreToolArtifactCommand(
    string Run,
    string Call,
    string Text)
    : ICommand<string>;

internal sealed class StoreToolArtifactHandler(
    Catalog Catalog,
    SqliteWriteContext writer)
    : CommandHandler<StoreToolArtifactCommand, string>
{
    /// <inheritdoc />
    protected override string Execute(StoreToolArtifactCommand message)
    {
        string run = message.Run;
        string text = message.Text;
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
                message.Call,
                run,
                root,
                now + 86400,
                text,
                size) != 1)
            throw new InvalidOperationException(
                    "unknown_tool_call");
        writer.Changed(run);
        return message.Call;
    }
}

internal sealed record ToolArtifactsQuery(string Owner, string Run)
    : IQuery<object>;

internal sealed class ToolArtifactsHandler(
    SqliteWriteContext writer,
    SqliteToolOperations ledger)
    : QueryHandler<ToolArtifactsQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(ToolArtifactsQuery message)
    {
        lock (writer.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return writer.Dispatch.ToolArtifacts.ToolArtifacts(
                       message.Run,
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
}

internal sealed record ReadToolArtifactQuery(
    string Run,
    string Id,
    int Offset)
    : IQuery<string>;

internal sealed class ReadToolArtifactHandler(
    SqliteWriteContext writer,
    SqliteToolOperations ledger)
    : QueryHandler<ReadToolArtifactQuery, string>
{
    /// <inheritdoc />
    protected override string Execute(ReadToolArtifactQuery message)
    {
        lock (writer.Sync)
            return System.Text.Json.JsonSerializer.Serialize(
                ledger.ArtifactPage(message.Run, message.Id, message.Offset, 512));
    }
}

internal sealed record ToolArtifactQuery(
    string Owner,
    string Run,
    string Id,
    long Offset)
    : IQuery<object>;

internal sealed class ToolArtifactHandler(
    SqliteWriteContext writer,
    SqliteToolOperations ledger)
    : QueryHandler<ToolArtifactQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(ToolArtifactQuery message)
    {
        lock (writer.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return ledger.ArtifactPage(message.Run, message.Id, message.Offset, 4096);
        }
    }
}
