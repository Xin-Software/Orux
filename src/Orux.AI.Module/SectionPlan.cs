using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Orux.Core;

namespace Orux.AI;

// Project the durable Context into a single provider request. Never mutate the checkpoint.
internal sealed class SectionPlan
{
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
        if (stimulus?["recent"] is JsonArray recent
            && recent.All(item => item is JsonObject turn && turn.ContainsKey("eventId")))
            for (int i = 0; i < recent.Count; i++)
                conversation.Add(
                    RequestCost.Estimate(recent[i]!.ToJsonString()),
                    () =>
                    {
                        recent.RemoveAt(0);
                        if (recent.Count == 0)
                            stimulus.Remove("recent");
                    },
                    i == recent.Count - 1
                );
        Optional(memory, "similarRequests", "procedureEffort", "reminders");
        Optional(work, "attention", "discoveries", "attentionSignals");
        work.Tokens = RequestCost.Message(messages[current]).Tokens
            - conversation.Tokens - memory.Tokens;
    }

    private void Optional(Group group, params string[] names)
    {
        foreach (string name in names)
            if (stimulus?[name] is { } node)
                group.Add(RequestCost.Estimate(node.ToJsonString()), () => stimulus.Remove(name));
    }

    private void IndexBatches()
    {
        foreach (Range batch in RequestCost.Exchanges(messages))
        {
            int tokens = messages[batch].Sum(m => RequestCost.Message(m).Tokens);
            execution.Add(tokens, () => omitted.Add(batch));
        }
        execution.Tokens = messages.Skip(current + 1)
            .Where(m => m.Role != ChatRole.System).Sum(m => RequestCost.Message(m).Tokens);
    }

    private Dictionary<string, int> Counts() => groups.ToDictionary(g => g.Name, g => g.Tokens);

    internal SectionReport Report() => new(
        policy.PreferredTokens,
        limit == int.MaxValue ? null : limit,
        fixedTokens,
        before,
        Counts(),
        omitted.Count
    );

    private Group? Select(bool hard, int capacity) =>
        groups.Where(g => g.Eligible(hard))
            .Where(g => hard || g != conversation || (long)g.Tokens * 100 > (long)capacity * g.Share)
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
            Candidate item = selected.Items.Dequeue();
            item.Release();
            selected.Tokens -= item.Tokens;
            if (selected == execution)
                RemoveBatch(ref cost);
            else
                ReplaceInput(ref cost);
        }
        ChatMessage[] result = changed ? messages.ToArray() : messages;
        if (changed)
            result[current] = new(ChatRole.User, stimulus!.ToJsonString());
        return omitted.Count == 0 ? result : RequestCost.Omit(result, omitted);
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
            cost.Tokens - previous.Tokens + next.Tokens
        );
        work.Tokens = next.Tokens - conversation.Tokens - memory.Tokens;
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
