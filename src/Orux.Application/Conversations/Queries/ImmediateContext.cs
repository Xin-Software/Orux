using System.Text.Json.Nodes;

namespace Orux.Application.Conversations.Queries;

// Read the newest eligible exchanges first. Never split a tool result from its call.
internal static class ImmediateContext
{
    internal static JsonObject Build(
        IEnumerable<RecentTurnsProjection> turns,
        string? route,
        int bytes)
    {
        var recent = new List<JsonNode>();
        var earlier = new List<JsonNode>();
        var dialogue = new JsonObject();
        int overhead = Envelope(dialogue);
        foreach (RecentTurnsProjection turn in turns)
        {
            if (earlier.Count == 0)
            {
                JsonObject view = View(turn, route);
                int cost = Capacity.SerializedSize(view.ToJsonString()) - 1;
                if (cost + overhead <= bytes)
                {
                    recent.Add(view);
                    bytes -= cost;
                    continue;
                }
            }
            if (route != null)
                break;
            earlier.Add(new JsonObject { ["memoryId"] = GraphMemory.Address(turn.Seq) });
            if (earlier.Count == ConversationCompaction.AddressLimit)
                break;
        }
        earlier.Reverse();
        foreach (JsonNode turn in earlier)
            ConversationCompaction.PreserveAddress(dialogue, turn);
        // The recovery directory also consumes workflow storage.
        while (recent.Count > 0 && bytes < Envelope(dialogue))
        {
            JsonNode oldest = recent[^1];
            recent.RemoveAt(recent.Count - 1);
            bytes += Capacity.SerializedSize(oldest.ToJsonString()) - 1;
            ConversationCompaction.PreserveAddress(dialogue, oldest);
        }
        recent.Reverse();
        dialogue["recent"] = new JsonArray([.. recent]);
        return dialogue;
    }

    private static int Envelope(JsonObject dialogue)
    {
        var shell = new JsonObject { ["recent"] = new JsonArray() };
        if (dialogue["compacted"] != null)
            shell["compacted"] = dialogue["compacted"]!.DeepClone();
        var wrapper = new JsonObject { ["experience"] = shell };
        return Capacity.SerializedSize(wrapper.ToJsonString());
    }

    private static JsonObject View(RecentTurnsProjection turn, string? route)
    {
        var view = new JsonObject
        {
            ["eventId"] = turn.Event,
            ["message"] = turn.Message,
            ["reply"] = turn.Reply,
        };
        if (route == null)
            view["memoryId"] = GraphMemory.Address(turn.Seq);
        if (turn.Calls != null)
            view["calls"] = JsonNode.Parse(turn.Calls);
        return view;
    }
}
