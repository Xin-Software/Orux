using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Hosting;

internal sealed partial class RecordOperations
{
    private void AddPressureCues(JsonObject view)
    {
        if (store.BudgetCue() is { } cue)
            view["allowance"] = cue;
        if (GC.GetGCMemoryInfo() is { HighMemoryLoadThresholdBytes: > 0 } memory
            && memory.MemoryLoadBytes >= memory.HighMemoryLoadThresholdBytes)
            view["runtimePressure"] = "Orux runtime reported high memory load at last GC.";
    }

    private string InspectResources(BrainReceipt item)
    {
        JsonObject snapshot = Object(Encode(store.WeeklyUsage()));
        DateTimeOffset observed = DateTimeOffset.UtcNow;
        snapshot["observedAt"] = observed;
        if (snapshot["resetAt"] is { } reset)
            snapshot["secondsToReset"] = Math.Max(
                0,
                (long)(reset.GetValue<DateTimeOffset>() - observed).TotalSeconds
            );
        snapshot["progress"] = JsonSerializer.SerializeToNode(
            store.ObjectiveProgress(item),
            JsonSerializerOptions.Web
        );
        snapshot["pressure"] = JsonSerializer.SerializeToNode(store.ResourcePressure());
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
            }
        );
        return snapshot.ToJsonString();
    }
}
