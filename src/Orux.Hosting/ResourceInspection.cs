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
        snapshot["eventId"] = item.EventId;
        snapshot["runId"] = item.RunId;
        return snapshot.ToJsonString();
    }
}
