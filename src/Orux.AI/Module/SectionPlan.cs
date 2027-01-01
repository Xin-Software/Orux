using Orux.Application.Brain;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace Orux.AI;

// Project the durable Context into a single provider request. Never mutate the checkpoint.
internal sealed class SectionPlan
{
    private static readonly HashSet<string> MemoryTools =
        ["recall", "investigate", "explore", "search_memory", "read_memory"];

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
    private readonly List<string> released = [];
    private int memoryBatches;
    private int omittedRecall;
    private int firstTurn;
    private bool changed;
    private int limit;

    internal SectionPlan(ChatMessage[] history, RequestCost cost, ContextSections sections)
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
        IndexFields();
        IndexBatches();
        fixedTokens = cost.Tokens - groups.Sum(g => g.Tokens);
        before = Counts();
    }

    private JsonObject? ReadStimulus()
    {
        if (current < 0 || messages[current].Contents is not [TextContent text])
            return null;
        try
        {
            if (JsonNode.Parse(text.Text) is JsonObject view
                && view["version"]?.ToString() == "1"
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

    private void IndexFields()
    {
        if (current < 0)
            return;
        Optional(conversation, "conversationBlocks");
        JsonObject? dialogue = stimulus?["experience"] as JsonObject ?? stimulus;
        if (dialogue?["immediate"] is JsonValue flag
            && flag.TryGetValue(out bool enabled) && enabled
            && dialogue["memoryIndex"] is JsonArray cards)
            IndexCards(cards);
        if (dialogue?["recent"] is JsonArray recent
            && recent.All(item => item is JsonObject turn && turn.ContainsKey("eventId")))
            for (int i = 0;
i < recent.Count;
i++)
                conversation.Add(
                    RequestCost.Estimate(recent[i]!.ToJsonString()),
                    () =>
                    {
                        firstTurn++;
                        PreserveAddress(dialogue, recent[0]!);
                        recent.RemoveAt(0);
                        if (recent.Count == 0)
                            dialogue.Remove("recent");
                    },
                    i == recent.Count - 1);
        Optional(memory, "memoryLink", "similarRequests", "procedureEffort", "reminders");
        Optional(work, "attention", "discoveries", "attentionSignals", "workingState");
        work.Tokens = RequestCost.Message(messages[current]).Tokens
            - conversation.Tokens - memory.Tokens;
    }

    private void IndexCards(JsonArray cards)
    {
        // Keep the highest ranked preview for as long as possible.
        foreach (JsonNode? card in cards.Reverse())
        {
            memory.Add(
                RequestCost.Estimate(card!.ToJsonString()),
                () => cards.RemoveAt(cards.Count - 1));
        }
    }

    private static void PreserveAddress(JsonObject dialogue, JsonNode turn)
    {
        if (turn["memoryId"] is not JsonValue address)
            return;
        if (dialogue["compacted"] is not JsonObject summary)
        {
            summary = new JsonObject { ["count"] = 0, ["memories"] = new JsonArray() };
            dialogue["compacted"] = summary;
        }
        if (summary["memories"] is not JsonArray keys)
            return;
        summary["count"] = (int)summary["count"]! + 1;
        summary["pressure"] = true;
        summary["last"] = new JsonObject
        {
            ["id"] = address.DeepClone(),
            ["title"] = string.Concat(turn["message"]!.ToString().EnumerateRunes().Take(64)),
            ["description"] = string.Concat(turn["reply"]!.ToString().EnumerateRunes().Take(96)),
        };
        keys.Add(address.DeepClone());
        if (keys.Count > 8)
            keys.RemoveAt(0);
    }

    private void Optional(Group group, params string[] names)
    {
        foreach (string name in names)
            if (stimulus?[name] is { } node)
                group.Add(
                    RequestCost.Estimate(node.ToJsonString()),
                    () =>
                    {
                        released.Add(name);
                        stimulus.Remove(name);
                    });
    }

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
        new(firstTurn, RecentCount(), omittedRecall, released.ToArray()));

    private int RecentCount() =>
        (stimulus?["experience"] as JsonObject ?? stimulus)?["recent"] is JsonArray recent
            ? recent.Count : 0;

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
        ChatMessage[] result = changed ? messages.ToArray() : messages;
        if (changed)
            result[current] = new(ChatRole.User, stimulus!.ToJsonString());
        return omitted.Count == 0 ? result : RequestCost.Omit(result, omitted);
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
        changed = true;
        RequestCost previous = lastInput ?? RequestCost.Message(messages[current]);
        RequestCost next = RequestCost.Message(new(ChatRole.User, stimulus!.ToJsonString()));
        lastInput = next;
        cost = new(
            cost.Bytes - previous.Bytes + next.Bytes,
            cost.Tokens - previous.Tokens + next.Tokens);
        work.Tokens = next.Tokens - conversation.Tokens - memory.Tokens + memoryBatches;
    }

    private void RemoveBatch(ref RequestCost cost)
    {
        foreach (ChatMessage message in messages[omitted[^1]])
        {
            RequestCost part = RequestCost.Message(message);
            cost = new(cost.Bytes - part.Bytes, cost.Tokens - part.Tokens);
        }
    }
}
