using Orux.Application;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Orux.Core;
using Orux.Persistence.Sqlite;

namespace Orux.Hosting;

internal sealed class DocumentEmbeddings : BackgroundService
{
    private readonly ICommandBus commands;
    private readonly IQueryBus queries;
    private readonly Catalog catalog;
    private readonly HttpClient? client;
    internal string? Model { get; }

    internal DocumentEmbeddings(
        ICommandBus commands,
        IQueryBus queries,
        Catalog catalog,
        IConfiguration config)
    {
        this.commands = commands;
        this.queries = queries;
        this.catalog = catalog;
        Model = config["ORUX_EMBEDDING_MODEL"];
        string? setting = config["ORUX_EMBEDDING_PORT"];
        if (Model == null && setting == null)
            return;
        if (string.IsNullOrWhiteSpace(Model) || Model.Length > 128
            || !int.TryParse(setting, out int port) || port is < 1 or > 65535)
            throw new InvalidDataException("Set ORUX_EMBEDDING_MODEL and ORUX_EMBEDDING_PORT.");
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            MaxConnectionsPerServer = 2,
        };
        client = new(handler)
        {
            BaseAddress = new Uri($"http://127.0.0.1:{port}/v1/embeddings"),
            Timeout = TimeSpan.FromSeconds(2),
            MaxResponseContentBufferSize = 65536,
        };
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (Model == null)
            return;
        while (!stoppingToken.IsCancellationRequested)
        {
            EmbeddingJob? job = queries.Get<NextEmbeddingQuery, EmbeddingJob?>(
                new NextEmbeddingQuery(Protocol.Owner, Model)).Value;
            if (job != null)
            {
                float[]? vector = await Embed(job.Input, stoppingToken);
                stoppingToken.ThrowIfCancellationRequested();
                try
                {
                    _ = commands.Send<FinishEmbeddingCommand, int>(
                        new FinishEmbeddingCommand(job, vector)).Value;
                }
                catch (SqliteException e) when (e.SqliteErrorCode == 13)
                {
                    // Stop dispatching when we cannot persist the attempt.
                    return;
                }
            }
            await Task.Delay(500, stoppingToken);
        }
    }

    private sealed record Result(float[] Embedding);
    private sealed record Response(string Model, Result[] Data);

    internal async Task<float[]?> Embed(string input, CancellationToken cancellation)
    {
        if (client == null)
            return null;
        try
        {
            catalog.Secrets.Reject(input);
            using var content = new StringContent(
                JsonSerializer.Serialize(new { model = Model, input }),
                System.Text.Encoding.UTF8,
                "application/json");
            using HttpResponseMessage response = await client.PostAsync("", content, cancellation);
            if (!response.IsSuccessStatusCode)
                return null;
            byte[] bytes = await response.Content.ReadAsByteArrayAsync(cancellation);
            Response? body = JsonSerializer.Deserialize<Response>(bytes, JsonSerializerOptions.Web);
            if (body?.Model != Model || body?.Data is not [{ Embedding: { } vector }])
                return null;
            return vector.Length is > 0 and <= 2048 && vector.All(float.IsFinite)
                && vector.Any(x => x != 0) ? vector : null;
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception e) when (e is ApiError or HttpRequestException or JsonException
            or IOException)
        {
            return null;
        }
    }

    public override void Dispose()
    {
        client?.Dispose();
        base.Dispose();
    }
}
