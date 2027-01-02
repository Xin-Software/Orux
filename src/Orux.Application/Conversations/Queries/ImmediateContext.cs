using System.Text.Json.Nodes;

namespace Orux.Application.Conversations.Queries;

// Read the newest eligible exchanges first. Never split a tool result from its call.
internal sealed class ImmediateContext(string? route, int available)
{
    private readonly List<JsonNode> recent = [];
    private int remaining = available;
    private bool compact;

    internal static JsonObject Build(
        IEnumerable<RecentTurnsProjection> turns,
        string? route,
        int bytes)
    {
        var earlier = new List<JsonNode>();
        var dialogue = new JsonObject();
        if (route == null)
            dialogue["local"] = true;
        var context = new ImmediateContext(route, bytes - Envelope(dialogue));
        foreach (RecentTurnsProjection turn in turns)
        {
            if (earlier.Count == 0 && context.Include(turn))
                continue;
            if (route != null)
                break;
            earlier.Add(new JsonObject { ["memoryId"] = GraphMemory.Address(turn.Seq) });
            if (earlier.Count == ConversationCompaction.AddressLimit)
                break;
        }
        return context.Complete(dialogue, earlier);
    }

    private bool Include(RecentTurnsProjection turn)
    {
        JsonObject view = View(turn);
        int cost = Size(view);
        if (route == null && (compact || cost > remaining))
        {
            if (!compact)
                remaining += Reduce();
            compact = true;
            ConversationCompaction.ReduceTools(view, false);
            cost = Size(view);
        }
        if (cost > remaining)
            return false;
        recent.Add(view);
        remaining -= cost;
        return true;
    }

    private JsonObject Complete(JsonObject dialogue, List<JsonNode> earlier)
    {
        int envelope = Envelope(dialogue);
        earlier.Reverse();
        foreach (JsonNode turn in earlier)
            ConversationCompaction.PreserveAddress(dialogue, turn);
        // The recovery directory also consumes workflow storage.
        while (recent.Count > 0 && remaining + envelope < Envelope(dialogue))
        {
            JsonNode oldest = recent[^1];
            recent.RemoveAt(recent.Count - 1);
            remaining += Size(oldest);
            ConversationCompaction.PreserveAddress(dialogue, oldest);
        }
        recent.Reverse();
        dialogue["recent"] = new JsonArray([.. recent]);
        return dialogue;
    }

    private static int Size(JsonNode turn) => Capacity.SerializedSize(turn.ToJsonString()) - 1;

    private int Reduce()
    {
        int saved = 0;
        bool latest = true;
        foreach (JsonNode turn in recent)
        {
            int before = Size(turn);
            if (ConversationCompaction.ReduceTools(turn, latest))
                latest = false;
            saved += before - Size(turn);
        }
        return saved;
    }

    private static int Envelope(JsonObject dialogue)
    {
        JsonNode shell = dialogue.DeepClone();
        shell["recent"] = new JsonArray();
        var wrapper = new JsonObject { ["experience"] = shell };
        return Capacity.SerializedSize(wrapper.ToJsonString());
    }

    private JsonObject View(RecentTurnsProjection turn)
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
