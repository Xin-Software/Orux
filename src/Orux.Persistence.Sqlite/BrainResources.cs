using Orux.Application;
using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ResourceAccounting
{
    internal object BrainResources(JsonElement request)
    {
        Fields.Object(request, "eventId", "itemId", "runId", "layer", "cursor");
        string? layer = Fields.Text(request, "layer", 16);
        if (layer is not (null or "discovery" or "foreground"))
            throw new ApiError(422, "invalid_layer");
        lock (writer.Sync)
        {
            var rows = writer.Brain.BrainOrigins.BrainResources(
                           Fields.Text(request, "eventId", 512),
                           Fields.Text(request, "itemId", 128),
                           Fields.Text(request, "runId", 128),
                           layer,
                           Fields.Text(request, "cursor", 128)).Select(r => new
                           {
                               runId = r.Id,
                               workflow = r.Workflow,
                               version = r.Version,
                               state = r.State,
                               created = r.Created,
                               updated = r.Updated,
                               environment = r.Environment,
                               environmentRevision = r.Revision,
                               parent = r.Parent,
                               root = r.Run,
                               eventId = r.Event,
                               itemId = r.Item,
                               layer = r.Layer,
                           }).ToList();
            return new
            {
                agent = writer.Brain.RequireBrain().Settings.Identity,
                weekly = Budget.WeeklyUsage(),
                hourlyRequests = accounting.RecentDiscoveryRequests(),
                items = rows.Take(4).Select(
                    execution => new { execution, usage = DirectUsage(execution.runId) }).ToArray(),
                cursor = rows.Count > 4 ? rows[3].runId : null,
            };
        }
    }

    private object DirectUsage(string run)
    {
        RecordPage<ModelInvocationRecord> page = Records.ModelInvocations("local", run, limit: 64);
        var recalls = writer.Usage.RecallReceipts.DirectUsage(run).Select(r => new
        {
            id = r.Id,
            visit = r.Visit,
            sources = JsonSerializer.Deserialize<BrainEvidence[]>(r.Sources),
            requests = JsonSerializer.Deserialize<string[]>(r.Requests),
            ambiguousRequests = JsonSerializer.Deserialize<string[]>(r.AmbiguousRequests),
        }).ToList();
        return new
        {
            totals = accounting.UsageForRun(run, false),
            attempts = page.Items,
            attemptCursor = page.NextCursor,
            pressure = Effort.ExecutionPressure(run),
            toolCalls = writer.Dispatch.LocalCalls.ReadDirectUsage(run),
            recalls,
            cost = (decimal?)null,
            currency = (string?)null,
        };
    }
}

internal sealed partial class SqliteAccounting
{
    // Count reservations including interrupted calls. A replayed settlement never adds a charge.
    internal long RecentDiscoveryRequests() =>
        (long)writer.Usage.Attempts.ReadRecentDiscoveryRequests(
                                DateTimeOffset.UtcNow.AddHours(-1).ToString("O"))!;

    private void CheckDiscoveryBudget(string root)
    {
        if (writer.Discovery.DiscoveryConfig.ReadCheckDiscoveryBudget(root)
            is long limit and >= 0 && RecentDiscoveryRequests() >= limit)
            throw new InvalidOperationException("discovery_request_limit");
    }
}

internal sealed record DiscoveryBudgetAvailableQuery(int Limit)
    : IQuery<bool>;

internal sealed class DiscoveryBudgetAvailableHandler(
    SqliteWriteContext writer,
    SqliteAccounting accounting)
    : QueryHandler<DiscoveryBudgetAvailableQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(DiscoveryBudgetAvailableQuery message)
    {
        int limit = message.Limit;
        lock (writer.Sync)
            return limit < 0 || accounting.RecentDiscoveryRequests() < limit;
    }
}

internal sealed record BrainResourcesQuery(JsonElement Request) : IQuery<object>;

internal sealed class BrainResourcesHandler(
    ResourceAccounting ledger) : QueryHandler<BrainResourcesQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(BrainResourcesQuery request) =>
        ledger.BrainResources(request.Request);
}
