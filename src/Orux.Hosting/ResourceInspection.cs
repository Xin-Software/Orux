using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class ResourceInspection(
    BudgetQueries budget,
    ResourceQueries usage)
{
    internal string InspectResources(BrainReceipt item, bool includeBudget)
    {
        JsonObject snapshot = includeBudget ? RecordJson.Object(RecordJson.Encode(budget.WeeklyUsage())) : new();
        DateTimeOffset observed = DateTimeOffset.UtcNow;
        snapshot["observedAt"] = observed;
        if (snapshot["resetAt"] is { } reset)
            snapshot["secondsToReset"] = Math.Max(
                0,
                (long)(reset.GetValue<DateTimeOffset>() - observed).TotalSeconds);
        snapshot["progress"] = JsonSerializer.SerializeToNode(
            usage.ObjectiveProgress(item),
            JsonSerializerOptions.Web);
        snapshot["pressure"] = JsonSerializer.SerializeToNode(usage.ResourcePressure());
        GCMemoryInfo memory = GC.GetGCMemoryInfo();
        snapshot["runtime"] = JsonSerializer.SerializeToNode(
            new
            {
                scope = "Orux runtime only",
                source = ".NET",
                processors = Environment.ProcessorCount,
                lastCollection = memory.Index == 0 ? null : new
                {
                    loadBytes = memory.MemoryLoadBytes,
                    highLoadBytes = memory.HighMemoryLoadThresholdBytes,
                    ageSeconds = (long?)null,
                },
            });
        return snapshot.ToJsonString();
    }
}
