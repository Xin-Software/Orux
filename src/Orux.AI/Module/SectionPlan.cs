using Orux.Application.Brain;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace Orux.AI;

// Project the durable Context into a single provider request. Never mutate the checkpoint.
internal sealed partial class SectionPlan
{
    private static readonly HashSet<string> MemoryTools =
        ["recall", "investigate", "explore", "search_memory", "read_memory", "memory_tree"];

    private readonly ChatMessage[] messages;
    private readonly ContextSections policy;
    private readonly Queue<Range> batches = new();
    private JsonArray? recent;
    private int execution;
    private int work;
    private readonly List<Range> omitted = [];
    private readonly Dictionary<string, int> before;
    private readonly int fixedTokens;
    private readonly int current;
    private readonly JsonObject? stimulus;
    private int memory;
    private int omittedRecall;
    private ConversationHistory dialogue = new();
    private ChatMessage[] prefix = [];
    private ChatMessage? input;
    private int limit;

    internal SectionPlan(
        ChatMessage[] history,
        ref RequestCost cost,
        ContextSections sections)
    {
        messages = history.ToArray();
        policy = sections;
        current = Array.FindLastIndex(history, m => m.Role == ChatRole.User);
        stimulus = ReadStimulus();
        IndexFields(ref cost);
        IndexBatches();
        before = Counts();
        fixedTokens = cost.Tokens - before.Values.Sum();
    }

    internal int ProjectedCount => messages.Length + dialogue.MessageCount + prefix.Length;

    private JsonObject? ReadStimulus()
    {
        if (current < 0 || messages[current].Contents is not [TextContent text])
            return null;
        try
        {
            if (JsonNode.Parse(text.Text) is not JsonObject view
                || view["message"] is not JsonValue message || !message.TryGetValue(out string? _))
                return null;
            if (view["version"]?.ToString() == "1"
                && view["stage"]?.ToString() == "operator"
                && view["source"]?.ToString() == "operator")
                return view;
        }
        catch (JsonException)
        {
            // An edited coordinator can supply plain text. Preserve it in full.
        }
        return null;
    }

    private void IndexFields(ref RequestCost cost)
    {
        if (current < 0)
            return;
        work = RequestCost.Message(messages[current]).Tokens;
        if (stimulus == null)
            return;
        input = new(ChatRole.User, stimulus["message"]!.GetValue<string>());
        JsonObject source = stimulus["experience"] as JsonObject ?? stimulus;
        if (source["recent"] is JsonArray recent && recent.All(IsExchange))
        {
            this.recent = recent;
            Rebuild();
        }
        ReplaceInput(ref cost);
    }

    private static bool IsExchange(JsonNode? node) =>
        node is JsonObject turn && turn["eventId"] is JsonValue
        && turn["message"] is JsonValue && turn["reply"] is JsonValue;

    private void IndexBatches()
    {
        execution = messages.Skip(current + 1)
            .Where(m => m.Role != ChatRole.System).Sum(m => RequestCost.Message(m).Tokens);
        foreach (Range batch in RequestCost.Exchanges(messages, includeLatest: true))
        {
            batches.Enqueue(batch);
            if (!IsMemoryBatch(batch))
                continue;
            int tokens = messages[batch].Sum(m => RequestCost.Message(m).Tokens);
            memory += tokens;
            execution -= tokens;
        }
    }

    private bool IsMemoryBatch(Range batch) => messages[batch.Start].Contents
        .OfType<FunctionCallContent>().All(c => MemoryTools.Contains(c.Name));

    // These measurements describe the request. They do not control eviction.
    private Dictionary<string, int> Counts() => new()
    {
        ["conversation"] = dialogue.Cost.Tokens,
        ["work"] = work,
        ["memory"] = memory,
        ["execution"] = execution,
    };

    internal SectionReport Report() => new(
        policy.PreferredTokens,
        limit == int.MaxValue ? null : limit,
        fixedTokens,
        before,
        Counts(),
        omitted.Count,
        new(dialogue.Start, dialogue.Count, omittedRecall, []));

    internal ChatMessage[] Render(int bytes, int ceiling, ref RequestCost cost)
    {
        Fit(bytes, ceiling, ref cost);
        ChatMessage[] result = omitted.Count == 0 ? messages : RequestCost.Omit(messages, omitted);
        if (input == null)
            return result;
        if (result == messages)
            result = messages.ToArray();
        result[current] = input;
        if (reference != null)
            result = [.. result[..(current + 1)], reference, .. result[(current + 1)..]];
        return dialogue.Insert(result, current, prefix);
    }

    private void Fit(int bytes, int ceiling, ref RequestCost cost)
    {
        limit = ceiling;
        int target = Math.Min(policy.PreferredTokens ?? ceiling, ceiling);
        while (cost.Tokens > target || cost.Bytes > bytes)
        {
            bool hard = cost.Tokens > ceiling || cost.Bytes > bytes;
            if (hard && summary != null && dialogue.Count <= 1)
                DropSummary(ref cost);
            else if (dialogue.Count > 1 || (dialogue.Count == 1 && hard && batches.Count <= 1))
            {
                JsonObject source = stimulus!["experience"] as JsonObject ?? stimulus!;
                ConversationCompaction.PreserveAddress(source, recent![dialogue.Start]!);
                dialogue.DropOldest();
                ReplaceInput(ref cost);
            }
            else if (batches.Count > 1 && (hard || !Local))
            {
                RemoveBatch(ref cost);
                UpdateReference(ref cost);
            }
            else
                break;
        }
    }

    private RequestCost? lastInput;

    private void ReplaceInput(ref RequestCost cost)
    {
        prefix = RecoveryMessages();
        RequestCost previous = lastInput ?? RequestCost.Message(messages[current]);
        RequestCost next = RequestCost.Message(input!) + dialogue.Cost;
        foreach (ChatMessage message in prefix)
            next += RequestCost.Message(message);
        lastInput = next;
        cost = new(
            cost.Bytes - previous.Bytes + next.Bytes,
            cost.Tokens - previous.Tokens + next.Tokens);
        work = next.Tokens - dialogue.Cost.Tokens;
    }

    private ChatMessage[] RecoveryMessages()
    {
        var result = new List<ChatMessage>();
        JsonObject source = stimulus!["experience"] as JsonObject ?? stimulus!;
        if (summary != null)
            result.Add(summary);
        if (source["compacted"]?["memories"] is JsonArray { Count: > 0 } ids)
        {
            string[] keys = ids.Select(id => id!.GetValue<string>()).ToArray();
            if (keys.All(IsMemory))
                result.Add(new(ChatRole.System, "Earlier memories: " + string.Join(" ", keys)));
        }
        if (stimulus!["continuation"] != null || stimulus["budgetProgress"] != null)
        {
            result.Add(new(
                ChatRole.System,
                "Check resumption evidence before repeating any action."));
            var evidence = new JsonObject
            {
                ["continuation"] = stimulus["continuation"]?.DeepClone(),
                ["budgetProgress"] = stimulus["budgetProgress"]?.DeepClone(),
            };
            result.Add(new(ChatRole.User, "Resumption evidence: " + evidence.ToJsonString()));
        }
        return result.ToArray();
    }

    private static bool IsMemory(string key) =>
        key.Length > 1 && key[0] == 'm' && key.Skip(1).All(char.IsAsciiDigit);

    private void RemoveBatch(ref RequestCost cost)
    {
        Range batch = batches.Dequeue();
        omitted.Add(batch);
        bool recall = IsMemoryBatch(batch);
        if (recall)
            omittedRecall++;
        foreach (ChatMessage message in messages[batch])
        {
            RequestCost part = RequestCost.Message(message);
            cost = new(cost.Bytes - part.Bytes, cost.Tokens - part.Tokens);
            if (recall)
                memory -= part.Tokens;
            else
                execution -= part.Tokens;
        }
    }
}
