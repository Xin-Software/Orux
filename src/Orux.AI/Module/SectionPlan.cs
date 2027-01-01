using Orux.Application.Brain;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace Orux.AI;

// Project the durable Context into a single provider request. Never mutate the checkpoint.
internal sealed class SectionPlan
{
    private static readonly HashSet<string> MemoryTools =
        ["recall", "investigate", "explore", "search_memory", "read_memory", "memory_tree"];

    private sealed record Candidate(int Tokens, Action Release, bool Protected = false);

    private sealed class Group(string name, int share)
    {
        internal string Name => name;
        internal int Share => share;
        internal int Tokens { get; set; }
        internal Queue<Candidate> Items { get; } = new();

        internal void Add(int tokens, Action release, bool protect = false)
        {
            Tokens += tokens;
            Items.Enqueue(new(tokens, release, protect));
        }

        internal bool Eligible(bool hard) =>
            Items.TryPeek(out Candidate? next) && (hard || !next.Protected);
    }

    private readonly ChatMessage[] messages;
    private readonly ContextSections policy;
    private readonly Group conversation;
    private readonly Group memory;
    private readonly Group work;
    private readonly Group execution;
    private readonly Group[] groups;
    private readonly List<Range> omitted = [];
    private readonly Dictionary<string, int> before;
    private readonly int fixedTokens;
    private readonly int current;
    private readonly JsonObject? stimulus;
    private int memoryBatches;
    private int omittedRecall;
    private readonly ConversationHistory dialogue = new();
    private ChatMessage[] prefix = [];
    private ChatMessage? input;
    private int limit;

    internal SectionPlan(
        ChatMessage[] history,
        ref RequestCost cost,
        ContextSections sections)
    {
        messages = history;
        policy = sections;
        SectionShares shares = sections.Shares!;
        conversation = new("conversation", shares.Conversation);
        memory = new("memory", shares.Memory);
        work = new("work", shares.Work);
        execution = new("execution", shares.Execution);
        groups = [execution, memory, work, conversation];
        current = Array.FindLastIndex(history, m => m.Role == ChatRole.User);
        stimulus = ReadStimulus();
        IndexFields(ref cost);
        IndexBatches();
        fixedTokens = cost.Tokens - groups.Sum(g => g.Tokens);
        before = Counts();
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
        work.Tokens = RequestCost.Message(messages[current]).Tokens;
        if (stimulus == null)
            return;
        input = new(ChatRole.User, stimulus["message"]!.GetValue<string>());
        JsonObject source = stimulus["experience"] as JsonObject ?? stimulus;
        if (source["recent"] is JsonArray recent && recent.All(IsExchange))
            IndexHistory(source, recent);
        ReplaceInput(ref cost);
    }

    private void IndexHistory(JsonObject source, JsonArray recent)
    {
        foreach (JsonNode? node in recent)
        {
            JsonNode turn = node!;
            RequestCost pair = dialogue.Add(turn);
            conversation.Add(
                pair.Tokens,
                () =>
                {
                    ConversationCompaction.PreserveAddress(source, turn);
                    dialogue.DropOldest(pair);
                },
                dialogue.Count == recent.Count);
        }
    }

    private static bool IsExchange(JsonNode? node) =>
        node is JsonObject turn && turn["eventId"] is JsonValue
        && turn["message"] is JsonValue && turn["reply"] is JsonValue;

    private void IndexBatches()
    {
        execution.Tokens = messages.Skip(current + 1)
            .Where(m => m.Role != ChatRole.System).Sum(m => RequestCost.Message(m).Tokens);
        Range[] batches = RequestCost.Exchanges(messages, includeLatest: true).ToArray();
        foreach (Range batch in batches)
        {
            int tokens = messages[batch].Sum(m => RequestCost.Message(m).Tokens);
            Group owner = messages[batch.Start].Contents.OfType<FunctionCallContent>()
                .All(c => MemoryTools.Contains(c.Name)) ? memory : execution;
            if (owner == memory)
            {
                memoryBatches += tokens;
                memory.Tokens += tokens;
                execution.Tokens -= tokens;
            }
            if (!batch.Equals(batches[^1]))
                owner.Items.Enqueue(new(tokens, () => ReleaseBatch(owner, batch)));
        }
    }

    private void ReleaseBatch(Group owner, Range batch)
    {
        omitted.Add(batch);
        if (owner == memory)
            omittedRecall++;
    }

    private Dictionary<string, int> Counts() => groups.ToDictionary(g => g.Name, g => g.Tokens);

    internal SectionReport Report() => new(
        policy.PreferredTokens,
        limit == int.MaxValue ? null : limit,
        fixedTokens,
        before,
        Counts(),
        omitted.Count,
        new(dialogue.Start, dialogue.Count - dialogue.Start, omittedRecall, []));

    private Group? Select(bool hard, int capacity) =>
        groups.Where(g => g.Eligible(hard))
            .Where(
                g => hard || g != conversation
                    || (long)g.Tokens * 100 > (long)capacity * g.Share)
            .MaxBy(g => (long)g.Tokens * 100 - (long)capacity * g.Share);

    internal ChatMessage[] Render(int bytes, int ceiling, ref RequestCost cost)
    {
        limit = ceiling;
        int target = Math.Min(policy.PreferredTokens ?? ceiling, ceiling);
        int capacity = Math.Max(0, target - fixedTokens);
        while (cost.Tokens > target || cost.Bytes > bytes)
        {
            bool hard = cost.Tokens > ceiling || cost.Bytes > bytes;
            Group? selected = Select(false, capacity) ?? (hard ? Select(true, capacity) : null);
            if (selected == null)
                break;
            Release(selected, ref cost);
        }
        ChatMessage[] result = omitted.Count == 0 ? messages : RequestCost.Omit(messages, omitted);
        if (input == null)
            return result;
        if (result == messages)
            result = messages.ToArray();
        result[current] = input;
        return dialogue.Insert(result, current, prefix);
    }

    private void Release(Group selected, ref RequestCost cost)
    {
        Candidate item = selected.Items.Dequeue();
        int count = omitted.Count;
        item.Release();
        selected.Tokens -= item.Tokens;
        if (omitted.Count > count)
        {
            if (selected == memory)
                memoryBatches -= item.Tokens;
            RemoveBatch(ref cost);
        }
        else
            ReplaceInput(ref cost);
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
        work.Tokens = next.Tokens - conversation.Tokens - memory.Tokens + memoryBatches;
    }

    private ChatMessage[] RecoveryMessages()
    {
        var result = new List<ChatMessage>();
        JsonObject source = stimulus!["experience"] as JsonObject ?? stimulus!;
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
        foreach (ChatMessage message in messages[omitted[^1]])
        {
            RequestCost part = RequestCost.Message(message);
            cost = new(cost.Bytes - part.Bytes, cost.Tokens - part.Tokens);
        }
    }
}
