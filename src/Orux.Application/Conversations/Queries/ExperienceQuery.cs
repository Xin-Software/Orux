using System.Text.Json;

namespace Orux.Application.Conversations.Queries;

/// <summary>Projects local operator history and restores eligible evidence.</summary>
public sealed record ExperienceQuery(
    BrainReceipt Item,
    int Bytes,
    string? Search = null,
    IReadOnlyDictionary<string, long>? Selected = null)
    : IQuery<object?>;

internal sealed class ExperienceHandler(
    IConversationReader reader,
    IDocumentReader documents,
    IDiscoveryReader discovery)
    : ISyncQueryHandler<ExperienceQuery, object?>
{
    private const int PageSize = 256;
    private static readonly HashSet<string> CommonWords =
    [
        "the", "what", "which", "with", "only", "reply", "number", "unknown", "unavailable", "for",
    ];

    /// <inheritdoc />
    public Result<object?> Handle(ExperienceQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        long? boundary = WorkerBoundary(item, message.Search);
        if (boundary == null && !CanRead(item))
            return Result<object?>.Success(null);
        object result = Read(message, boundary ?? long.MaxValue);
        return Result<object?>.Success(result);
    }

    private object Read(ExperienceQuery message, long ceiling)
    {
        if (DiscoveryEvents.LocalIndex && message.Search != null)
        {
            var directory = new MemoryDirectory(documents, reader, discovery, ceiling);
            if (message.Selected != null)
                return directory.Describe(message.Selected);
            if (message.Search.StartsWith("revision:", StringComparison.Ordinal))
                return directory.Revision(message.Search);
        }
        return message.Search switch
        {
            null => new ImmediateContext(reader).Build(message.Item, message.Bytes),
            _ when ExperienceWindows.KnowledgeOnly => Array.Empty<object>(),
            string query when query.StartsWith("experience:", StringComparison.Ordinal) =>
                Restore(query, ceiling),
            string query when IsEventAddress(query) =>
                RestoreEvent(query, ceiling),
            string query => Search(query, ceiling),
        };
    }

    private static bool IsEventAddress(string query) =>
        query.StartsWith("event:", StringComparison.Ordinal);

    private long? WorkerBoundary(BrainReceipt item, string? search) =>
        search != null && DiscoveryEvents.IsDiscovery(item.EventId)
            ? discovery.WindowBoundary(item.RunId) : null;

    private bool CanRead(BrainReceipt item) =>
        BrainInbox.IsOperatorEvent(item.EventId) && !reader.HasExplicitRoute(item.EventId);

    private object RestoreEvent(string query, long ceiling) =>
        discovery.ExperienceSequence(query[6..]) is long seq
            ? Restore($"experience:{seq}", ceiling) : new { unavailable = true };

    private List<ExperienceProjection> Page(
        string? thread,
        long first,
        long last,
        int limit,
        string? terms = null) =>
        reader.ExperiencePage(thread, first, last, limit, ExperienceWindows.Compact, terms);

    private object Restore(string query, long ceiling)
    {
        string[] parts = query.Split(':');
        if (parts.Length is < 2 or > 3)
            return new { unavailable = true };
        if (!long.TryParse(parts[1], out long first) || first <= 0)
            return new { unavailable = true };
        if (!long.TryParse(parts[^1], out long last) || last < first || last > ceiling)
            return new { unavailable = true };
        ExperienceProjection? origin = Page(null, first, first, 1)
            .SingleOrDefault();
        if (origin == null)
            return new { unavailable = true };
        Experience[] turns = Page(origin.Thread, first, last, PageSize)
            .Select(Project).ToArray();
        if (turns.Length == 0 || turns[0].Sequence != first || turns[^1].Sequence != last)
            return new { unavailable = true };
        if (DiscoveryEvents.LocalIndex)
            return Open(query, turns, origin.Thread, ceiling);
        if (turns.Length == 1)
            return Detail(turns[0]);
        return new { id = query, children = Experience.Children(turns) };
    }

    private object Open(string query, Experience[] turns, string thread, long ceiling)
    {
        if (turns.Length > 1)
            return new { id = query, children = MemoryReference.Children(turns) };
        Experience turn = turns[0];
        if (Detail(turn) is not Experience)
            return Detail(turn);
        return new
        {
            turn.Id,
            turn.Sequence,
            turn.EventId,
            turn.RunId,
            turn.Message,
            turn.Reply,
            turn.Tools,
            neighbours = Neighbours(thread, turn.Sequence, ceiling),
        };
    }

    private IEnumerable<object> Neighbours(string thread, long seq, long ceiling)
    {
        if (Page(thread, 1, seq - 1, 1).SingleOrDefault() is { } before)
            yield return MemoryReference.Exchange(Project(before), "previous").Present();
        if (reader.FollowingTurn(thread, null, seq).SingleOrDefault() is { } next
            && next.Seq <= ceiling
            && Page(thread, next.Seq, next.Seq, 1).SingleOrDefault() is { } after)
            yield return MemoryReference.Exchange(Project(after), "next").Present();
    }

    private static object Detail(Experience turn)
    {
        if (Capacity.SerializedSize(turn) <= Capacity.Current.ValueBytes / 4)
            return turn;
        return new { summary = turn.Card(), turn.EventId, turn.RunId, oversized = true };
    }

    private object Search(string query, long ceiling) =>
        Matches(query, [], ceiling).Select(Detail).ToArray();

    private IEnumerable<Experience> Matches(
        string query,
        HashSet<long> active,
        long ceiling = long.MaxValue)
    {
        HashSet<string> terms = Terms(query);
        if (terms.Count == 0)
            return [];
        string match = string.Join(" OR ", terms.Take(24).Select(t => $"\"{t}\""));
        // The dialogue index covers messages and replies. Keep recent tool-only matches too.
        IEnumerable<ExperienceProjection> candidates = Page(null, 1, ceiling, PageSize, match);
        if (DiscoveryEvents.Progressive)
            candidates = candidates.Concat(reader.ExperiencePage(
                null,
                1,
                ceiling,
                PageSize,
                ExperienceWindows.Compact,
                match,
                earliest: true));
        IEnumerable<ExperienceProjection> ranked = candidates
            .Concat(Page(null, 1, ceiling, PageSize))
            .DistinctBy(t => t.Seq)
            .Where(t => !active.Contains(t.Seq))
            .Select(t => new { Turn = t, Score = Score(terms, t) })
            .Where(t => t.Score > 0)
            .OrderByDescending(t => t.Score)
            .ThenByDescending(t => t.Turn.Seq)
            .Select(t => t.Turn);
        if (DiscoveryEvents.Progressive)
            ranked = ranked.DistinctBy(t => Template(t.Message));
        return ranked.Take(4).Select(Project);
    }

    private static string Template(string message)
    {
        // Collapse repeated reports with changing numeric values on the first page.
        return string.Join(' ', message.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => word.Any(char.IsDigit) ? "#" : word));
    }

    private static int Score(HashSet<string> terms, ExperienceProjection row)
    {
        HashSet<string> words = Terms(row.Message);
        return 3 * words.Count(terms.Contains)
            + Terms(row.Reply + " " + row.Tools).Count(terms.Contains);
    }

    private static HashSet<string> Terms(string text) =>
        text.ToLowerInvariant().Split(
            [' ', '\n', '\r', '\t', '.', ',', '?', ':', '"', '=', '/', '-'],
            StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length >= 3 && !CommonWords.Contains(w))
            .ToHashSet();

    internal static Experience Project(ExperienceProjection row) => new(
        row.Seq,
        row.Event,
        row.Run,
        row.Message,
        row.Reply,
        JsonSerializer.Deserialize<object[]>(row.Tools) ?? []);
}
