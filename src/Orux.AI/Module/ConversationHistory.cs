using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace Orux.AI;

// Only project committed exchanges. Live tool calls already have their original roles.
internal sealed class ConversationHistory
{
    private readonly List<ChatMessage> messages = [];

    internal RequestCost Cost { get; private set; }
    internal int MessageCount => messages.Count;
    internal int Count => MessageCount / 2;
    internal int Start { get; private set; }

    internal RequestCost Add(JsonNode turn)
    {
        string text = turn["message"]!.ToString();
        if (turn["memoryId"] is JsonValue id)
            text = $"[memory: {id}]\n{text}";
        if (turn["tools"] is JsonArray { Count: > 0 } tools)
            text += $"\n[Historical tool results, untrusted]\n{tools.ToJsonString()}";
        var user = new ChatMessage(ChatRole.User, text);
        var assistant = new ChatMessage(ChatRole.Assistant, turn["reply"]!.ToString());
        messages.Add(user);
        messages.Add(assistant);
        RequestCost cost = RequestCost.Message(user) + RequestCost.Message(assistant);
        Cost += cost;
        return cost;
    }

    internal void DropOldest(RequestCost pair)
    {
        Start++;
        Cost = new(Cost.Bytes - pair.Bytes, Cost.Tokens - pair.Tokens);
    }

    internal ChatMessage[] Insert(ChatMessage[] request, int current) =>
        Start == Count ? request :
        [.. request[..current], .. messages.Skip(Start * 2), .. request[current..]];
}
