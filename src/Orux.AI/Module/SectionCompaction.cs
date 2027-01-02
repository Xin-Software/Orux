using Microsoft.Extensions.AI;
using Orux.Domain;
using Orux.Application.Brain;
using Orux.Application.Recall.Commands;
using System.Text.Json.Nodes;

namespace Orux.AI;

internal sealed partial class SectionPlan
{
    private ChatMessage? summary;
    private string? summaryId;
    private ChatMessage? reference;

    internal bool Local => recent != null
        && stimulus?["experience"]?["local"]?.ToString() == "true";

    private void Rebuild()
    {
        dialogue = new();
        HashSet<string> used = messages.SelectMany(m => m.Contents)
            .OfType<FunctionCallContent>().Select(c => c.CallId).ToHashSet();
        foreach (JsonNode? turn in recent!)
            dialogue.Add(turn!, used);
    }

    internal async Task<RequestCost> CompactAsync(
        RollingSummary rolling,
        RequestCost cost,
        CancellationToken cancellation)
    {
        ConversationState state = rolling.State;
        RestoreSummary(state.Summary, ref cost);
        int trigger = Math.Min(policy.PreferredTokens ?? rolling.Ceiling, rolling.Ceiling);
        bool pressure = cost.Tokens > trigger || cost.Bytes > rolling.Bytes;
        CompactLive(state, pressure, ref cost);
        if (!pressure)
            return cost;

        CompactHistory();
        Rebuild();
        ReplaceInput(ref cost);
        int target = trigger / 2;
        int cap = Math.Min(2048, target / 4);
        if (!state.HasSpareCall || target <= fixedTokens || dialogue.Count <= 1
            || cost.Tokens <= target)
            return cost;

        int previous = summary == null ? 0 : RequestCost.Message(summary).Tokens;
        int retained = cost.Tokens - dialogue.Cost.Tokens - previous;
        while (dialogue.Count > 1 && retained + dialogue.Cost.Tokens + cap > target)
            dialogue.DropOldest();
        if (dialogue.Start == 0)
            return cost;
        GraphMemory? next = await rolling.AdvanceAsync(
            recent!.Take(dialogue.Start).ToArray(),
            cap,
            cancellation);
        Rebuild();
        RestoreSummary(next ?? state.Summary, ref cost);
        return cost;
    }

    private void RestoreSummary(GraphMemory? node, ref RequestCost cost)
    {
        if (node == null)
            return;
        summaryId = node.Id;
        summary = new(
            ChatRole.Assistant,
            $"Earlier conversation summary [{node.Id}]\n{node.Body.Content}");
        HashSet<long> covered = node.Sources.ToHashSet();
        // A later tool round can reuse the checkpoint from before compaction.
        if (recent!.RemoveAll(turn => covered.Contains(RollingSummary.Sequence(turn))) > 0)
            Rebuild();
        ReplaceInput(ref cost);
    }

    private void DropSummary(ref RequestCost cost)
    {
        summary = null;
        var address = new JsonObject { ["memoryId"] = summaryId };
        ConversationCompaction.PreserveAddress(stimulus!["experience"]!.AsObject(), address);
        ReplaceInput(ref cost);
    }

    private void CompactLive(ConversationState state, bool pressure, ref RequestCost cost)
    {
        if (state.Calls == 0)
            return;
        if (pressure)
        {
            while (batches.Count > 1)
                RemoveBatch(ref cost);
        }
        int remaining = batches.Sum(batch => messages[batch.Start].Contents
            .OfType<FunctionCallContent>().Count());
        if (state.Calls <= remaining)
            return;
        reference = ConversationHistory.Reference(state.Active, state.Calls - remaining);
        ReplaceInput(ref cost);
    }

    private void CompactHistory()
    {
        bool keepLast = batches.Count == 0;
        foreach (JsonNode? turn in recent!.Reverse())
        {
            if (ConversationCompaction.ReduceTools(turn!, keepLast))
                keepLast = false;
        }
    }
}
