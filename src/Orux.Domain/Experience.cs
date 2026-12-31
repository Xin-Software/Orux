using System.Text.Json;

namespace Orux.Domain;

/// <summary>Identifies one settled exchange and its captured local tool evidence.</summary>
public sealed record Experience(
    long Sequence,
    string EventId,
    string RunId,
    string Message,
    string Reply,
    JsonElement Tools)
{
    /// <summary>Returns an address that survives compaction and restart.</summary>
    public string Id => $"experience:{Sequence}";

    /// <summary>Returns a complete chronological suffix within the history allowance.</summary>
    public static Experience[] Retain(IReadOnlyList<Experience> turns, int bytes)
    {
        int first = turns.Count;
        int remaining = bytes - 2;
        while (first > 0)
        {
            remaining -= JsonSerializer.SerializeToUtf8Bytes(
                turns[first - 1],
                JsonSerializerOptions.Web).Length + 1;
            if (remaining < 0)
                break;
            first--;
        }
        return turns.Skip(first).ToArray();
    }

    /// <summary>Groups displaced turns without splitting an exchange or losing its address.</summary>
    public static object Describe(Experience[] turns)
    {
        ArgumentOutOfRangeException.ThrowIfZero(turns.Length);
        if (turns.Length == 1)
            return turns[0].Card();
        return new
        {
            id = $"experience:{turns[0].Sequence}:{turns[^1].Sequence}",
            count = turns.Length,
            first = turns[0].Card(),
            last = turns[^1].Card(),
        };
    }

    /// <summary>Exposes children of a compact range, down to individual evidence records.</summary>
    public static object[] Children(Experience[] turns)
    {
        if (turns.Length <= 4)
            return turns.Select(t => t.Card()).ToArray();
        int split = turns.Length / 2;
        return [Describe(turns[..split]), Describe(turns[split..])];
    }

    /// <summary>Produces a bounded navigation cue from original evidence.</summary>
    public object Card() => new
    {
        id = Id,
        title = Short(Message, 64),
        description = Short(Reply, 96),
        tools = Tools.GetArrayLength(),
    };

    private static string Short(string text, int length) =>
        text.Length <= length ? text : string.Concat(text.EnumerateRunes().Take(length)) + "…";
}
