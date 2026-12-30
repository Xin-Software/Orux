using Orux.Application.RunManagement;
using Orux.Application;
using System.Text.Json;

namespace Orux.Hosting;

/// <summary>Streams execution changes from the latest committed state.</summary>
public static class ExecutionChanges
{
    /// <summary>Sends record changes and provisional previews as server-sent events.</summary>
    public static async Task Stream(
        HttpContext ctx,
        string id,
        IQueryBus queries,
        Catalog catalog)
    {
        string owner = Protocol.Owner;
        _ = queries.Get<GetRunQuery, Run>(new(owner, id)).Require();
        ctx.Response.ContentType = "text/event-stream";
        ctx.Response.Headers.CacheControl = "no-store";
        await ctx.Response.StartAsync(ctx.RequestAborted);
        long? revision = null;
        ExecutionPreviews.Preview? prior = null;
        try
        {
            while (!ctx.RequestAborted.IsCancellationRequested)
            {
                ExecutionRecordChange change =
                    queries.Get<RecordChangeQuery, ExecutionRecordChange>(
                        new(owner, id)).Require();
                if (revision != change.Revision)
                {
                    await Send("records", change);
                    revision = change.Revision;
                }
                ExecutionPreviews.Preview? preview = catalog.Previews.Read(id);
                if (preview != null && preview != prior)
                    await Send(
                        "preview",
                        new
                        {
                            executionId = id,
                            kind = preview.Kind,
                            invocationId = preview.Kind == "process.preview"
                                ? preview.Attempt : null,
                            text = preview.Text,
                            provisional = true
                        });
                prior = preview;
                await Task.Delay(150, ctx.RequestAborted);
            }
        }
        catch (OperationCanceledException)
        {
        }
        async Task Send(string kind, object value)
        {
            using CancellationTokenSource deadline =
                CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted);
            deadline.CancelAfter(TimeSpan.FromSeconds(5));
            string data = JsonSerializer.Serialize(value, JsonSerializerOptions.Web);
            await ctx.Response.WriteAsync($"event: {kind}\ndata: {data}\n\n", deadline.Token);
            await ctx.Response.Body.FlushAsync(deadline.Token);
        }
    }
}
