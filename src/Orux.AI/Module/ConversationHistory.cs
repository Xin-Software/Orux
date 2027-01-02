using Orux.Application.Brain;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace Orux.AI;

// Prior calls are provider history only. They never enter the executable workflow context.
internal sealed class ConversationHistory
{
    private readonly List<ChatMessage> messages = [];
    private readonly Queue<(int End, RequestCost Cost)> turns = new();
    private int offset;

    internal RequestCost Cost { get; private set; }
    internal int MessageCount => messages.Count;
    internal int Count => turns.Count;
    internal int Start { get; private set; }

    internal void Add(JsonNode turn, HashSet<string> used)
    {
        int first = messages.Count;
        messages.Add(new(ChatRole.User, turn["message"]!.ToString()));
        if (turn["toolCount"] is JsonValue count)
            messages.Add(Reference(turn["memoryId"]!.ToString(), count.GetValue<int>()));
        if (turn["calls"] is JsonArray calls)
            AddCalls(calls, turn["eventId"]!.ToString(), used);
        messages.Add(new(ChatRole.Assistant, turn["reply"]!.ToString()));
        RequestCost cost = default;
        for (int i = first; i < messages.Count; i++)
            cost += RequestCost.Message(messages[i]);
        turns.Enqueue((messages.Count, cost));
        Cost += cost;
    }

    internal static ChatMessage Reference(string id, int count)
    {
        string range = ConversationCompaction.CallRange(id, count);
        return new(ChatRole.Assistant, "Earlier tool results: " + range);
    }

    private void AddCalls(JsonArray calls, string source, HashSet<string> used)
    {
        // Provider call IDs must be short, unique and independent of user-supplied event IDs.
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)))[..16];
        int index = 0;
        foreach (IGrouping<int, JsonNode?> batch in calls.GroupBy(c => (int)c!["round"]!))
        {
            var assistant = new ChatMessage(ChatRole.Assistant, new List<AIContent>());
            messages.Add(assistant);
            foreach (JsonNode? entry in batch)
            {
                JsonNode call = entry!;
                string id = "hist_" + key + "_" + index++;
                while (!used.Add(id))
                    id += "_";
                assistant.Contents.Add(new FunctionCallContent(
                    id,
                    (string)call["name"]!,
                    call["arguments"]?.Deserialize<Dictionary<string, object?>>()));
                JsonElement value = call["result"].Deserialize<JsonElement>();
                var result = new FunctionResultContent(id, value);
                messages.Add(new(ChatRole.Tool, [result]));
            }
        }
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
