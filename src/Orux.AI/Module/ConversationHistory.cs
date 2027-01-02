using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace Orux.AI;

// Completed turns contain only the original user and assistant messages.
internal sealed class ConversationHistory
{
    private readonly List<ChatMessage> messages = [];
    private readonly Queue<(int End, RequestCost Cost)> turns = new();
    private int offset;

    internal RequestCost Cost { get; private set; }
    internal int MessageCount => messages.Count;
    internal int Count => turns.Count;
    internal int Start { get; private set; }

    internal void Add(JsonNode turn)
    {
        int first = messages.Count;
        messages.Add(new(ChatRole.User, turn["message"]!.ToString()));
        messages.Add(new(ChatRole.Assistant, turn["reply"]!.ToString()));
        RequestCost cost = default;
        for (int i = first; i < messages.Count; i++)
            cost += RequestCost.Message(messages[i]);
        turns.Enqueue((messages.Count, cost));
        Cost += cost;
    }

    internal void DropOldest()
    {
        (int end, RequestCost pair) = turns.Dequeue();
        offset = end;
        Start++;
        Cost = new(Cost.Bytes - pair.Bytes, Cost.Tokens - pair.Tokens);
    }

    internal ChatMessage[] Insert(ChatMessage[] request, int current, ChatMessage[] prefix) =>
        [
            .. request[..current],
            .. prefix,
            .. messages.Skip(offset),
            .. request[current..],
        ];
}
