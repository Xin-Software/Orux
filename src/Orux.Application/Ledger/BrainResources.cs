using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed class BrainResourceReader(
    IBrainReader brain,
    IUsageReader usage,
    IDispatchReader dispatch,
    BudgetReader budget,
    ModelInvocationsReader models,
    IAccountingProjection accounting,
    IEffortHistoryProjection Effort)
{
    internal object BrainResources(JsonElement request)
    {
        Fields.Object(request, "eventId", "itemId", "runId", "layer", "cursor");
        string? layer = Fields.Text(request, "layer", 16);
        if (layer is not (null or "discovery" or "foreground"))
            throw new ApiError(422, "invalid_layer");

        var rows = brain.BrainResources(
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
            agent = brain.RequireBrain().Settings.Identity,
            weekly = budget.Read(new()),
            hourlyRequests = accounting.RecentDiscoveryRequests(),
            items = rows.Take(4).Select(
                execution => new { execution, usage = DirectUsage(execution.runId) }).ToArray(),
            cursor = rows.Count > 4 ? rows[3].runId : null,
        };
    }

    private object DirectUsage(string run)
    {
        RecordPage<ModelInvocationRecord> page = models.Read(new("local", run, null, 64));
        var recalls = usage.DirectUsage(run).Select(r => new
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
            toolCalls = dispatch.ReadDirectUsage(run),
            recalls,
            cost = (decimal?)null,
            currency = (string?)null,
        };
    }
}

internal sealed partial class LedgerAccounting
{
    // Count reservations including interrupted calls. A replayed settlement never adds a charge.
    /// <inheritdoc />
    public long RecentDiscoveryRequests() =>
        (long)writer.Usage.ReadRecentDiscoveryRequests(
                                DateTimeOffset.UtcNow.AddHours(-1).ToString("O"))!;

    private void CheckDiscoveryBudget(string root)
    {
        if (writer.Discovery.DiscoveryLimit(root)
            is long limit and >= 0 && RecentDiscoveryRequests() >= limit)
            throw new InvalidOperationException("discovery_request_limit");
    }
}
