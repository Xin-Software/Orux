using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Orux.Core;

namespace Orux.AI;

// Logical request size and approximate input tokens have different units.
// Keep the two additive so dropping a turn never reserializes the conversation.
internal readonly record struct RequestCost(int Bytes, int Tokens)
{
    public static RequestCost operator +(RequestCost a, RequestCost b) =>
        new(checked(a.Bytes + b.Bytes), checked(a.Tokens + b.Tokens));

    internal static RequestCost Declarations(ChatOptions options, JsonElement? schema)
    {
        var cost = new RequestCost(1, 48); // array opening and estimated request framing
        void Include(string? text)
        {
            if (text != null)
                cost += new RequestCost(Encoding.UTF8.GetByteCount(text), Estimate(text));
        }
        Include(options.Instructions);
        Include(schema?.GetRawText());
        foreach (AIFunctionDeclaration tool in options.Tools?.OfType<AIFunctionDeclaration>() ?? [])
        {
            Include(tool.Name);
            Include(tool.Description);
            Include(tool.JsonSchema.GetRawText());
            cost += new RequestCost(0, 8);
        }
        return cost;
    }

    internal static RequestCost Message(ChatMessage message)
    {
        int tokens = 8 + Estimate(message.AuthorName ?? "");
        foreach (AIContent part in message.Contents)
            tokens += part switch
            {
                TextContent text => Estimate(text.Text),
                DataContent => 0, // No portable image cost. Handled separately at admission.
                _ => Estimate(JsonSerializer.Serialize(part)),
            };
        // One separator per message, with the final separator standing for ']'.
        return new(Capacity.SerializedSize(message) + 1, tokens);
    }

    private static int GroupSize(int scalar) => scalar switch
    {
        >= 'a' and <= 'z' or >= 'A' and <= 'Z' => 5,
        >= '0' and <= '9' => 3,
        > 127 => 0,
        _ => 2,
    };

    // Approximate subwords within ASCII runs. Count Unicode scalars directly
    // instead of charging UTF-16 surrogates or JSON escape sequences.
    internal static int Estimate(string text)
    {
        int tokens = 0,
            spaces = 0,
            previous = 0,
            remaining = 0;
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (rune.Value == ' ')
            {
                // Allow one separator to join the next word, then group indentation.
                if (++spaces % 8 == 2)
                    tokens++;
                previous = 0;
                continue;
            }
            spaces = 0;
            int group = GroupSize(rune.Value);
            if (group != previous || remaining == 0)
            {
                tokens += rune.Value >= 0x10000 ? 2 : 1;
                previous = group;
                remaining = group;
            }
            if (remaining > 0)
                remaining--;
        }
        return tokens;
    }

    // Only Managed Agent supplies history. A user message begins a turn
    // including all its assistant calls and tool results. Keep the objective
    // where possible and never discard the current turn.
    internal static IEnumerable<Range> DroppableTurns(ChatMessage[] messages)
    {
        int[] starts = Enumerable
            .Range(0, messages.Length)
            .Where(i => messages[i].Role == ChatRole.User)
            .ToArray();
        for (int i = 1; i < starts.Length - 1; i++)
            yield return starts[i]..starts[i + 1];
        if (starts.Length > 1)
            yield return starts[0]..starts[1];
    }

    internal static ChatMessage[] Omit(ChatMessage[] messages, IEnumerable<Range> turns)
    {
        bool[] remove = new bool[messages.Length];
        foreach (Range turn in turns)
            for (int j = turn.Start.Value; j < turn.End.Value; j++)
                remove[j] = messages[j].Role != ChatRole.System;
        return messages.Where((_, i) => !remove[i]).ToArray();
    }

    internal static ChatMessage[] Select(
        ChatMessage[] messages,
        ref RequestCost cost,
        int bytes,
        int tokens
    )
    {
        if (cost.Bytes <= bytes && cost.Tokens <= tokens)
            return messages;
        List<Range> omitted = [];
        foreach (Range turn in DroppableTurns(messages))
        {
            omitted.Add(turn);
            for (int j = turn.Start.Value; j < turn.End.Value; j++)
            {
                if (messages[j].Role == ChatRole.System)
                    continue;
                RequestCost item = Message(messages[j]);
                cost = new(cost.Bytes - item.Bytes, cost.Tokens - item.Tokens);
            }
            if (cost.Bytes <= bytes && cost.Tokens <= tokens)
                break;
        }
        return Omit(messages, omitted);
    }
}
