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
        foreach (JsonNode? turn in recent!)
            dialogue.Add(turn!);
    }

    internal async Task<RequestCost> CompactAsync(
        RollingSummary rolling,
        RequestCost cost,
        CancellationToken cancellation)
    {
        ConversationState state = rolling.State;
        RestoreSummary(state.Summary, ref cost);
        int trigger = Math.Min(policy.PreferredTokens ?? rolling.Ceiling, rolling.Ceiling);
        CompactLive(state, trigger, rolling.Bytes, ref cost);
        if (cost.Tokens <= trigger && cost.Bytes <= rolling.Bytes)
            return cost;

        // Byte pressure also applies to models with an unknown token window.
        int target = Math.Min(trigger, cost.Tokens) / 2;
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

    private ConversationState? active;

    private void CompactLive(
        ConversationState state,
        int tokens,
        int bytes,
        ref RequestCost cost)
    {
        if (state.Calls == 0)
            return;
        active = state;
        int offset = UpdateReference(ref cost);
        if (offset < 0)
            return;
        foreach (Range batch in batches.Take(batches.Count - 1))
        {
            // Preserve the active turn verbatim until a complete batch must be reduced.
            if (cost.Tokens <= tokens && cost.Bytes <= bytes)
                break;
            bool recall = IsMemoryBatch(batch);
            for (int i = batch.Start.Value + 1; i < batch.End.Value; i++)
            {
                ChatMessage prior = messages[i];
                messages[i] = ToolReference.Replace(prior, state.Active, ref offset);
                RequestCost old = RequestCost.Message(prior);
                RequestCost next = RequestCost.Message(messages[i]);
                int delta = next.Tokens - old.Tokens;
                cost = new(cost.Bytes + next.Bytes - old.Bytes, cost.Tokens + delta);
                if (recall)
                    memory += delta;
                else
                    execution += delta;
            }
        }
    }

    // Only checkpoint or hard-limit eviction needs a separate recovery range.
    private int UpdateReference(ref RequestCost cost)
    {
        if (active == null)
            return 0;
        int remaining = batches.Sum(batch => messages[batch.Start].Contents
            .OfType<FunctionCallContent>().Count());
        int offset = active.Calls - remaining;
        if (offset <= 0)
            return offset;
        RequestCost old = reference == null ? default : RequestCost.Message(reference);
        string range = ConversationCompaction.CallRange(active.Active, offset);
        reference = new(ChatRole.Assistant, "Earlier tool results: " + range);
        RequestCost next = RequestCost.Message(reference);
        cost = new(cost.Bytes + next.Bytes - old.Bytes, cost.Tokens + next.Tokens - old.Tokens);
        work += next.Tokens - old.Tokens;
        return offset;
    }
}
