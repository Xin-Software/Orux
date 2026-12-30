using Orux.Core;
using System.Text.Json;

namespace Orux.Application.Conversations;

/// <summary>Describes retained conversation context and attention limits.</summary>
public static class FocusHistory
{
    /// <summary>Carries observation data.</summary>
    public sealed record Observation(
        long Seq,
        string EventId,
        string Message,
        string Reply,
        bool Evaluated,
        bool Archived,
        string RunId);

    /// <summary>Carries history page data.</summary>
    public sealed record HistoryPage(
        string Id,
        string Objective,
        long Revision,
        string Level,
        string Cue,
        Observation[] Turns,
        bool More);

    /// <summary>Carries attention limit data.</summary>
    public sealed record AttentionLimit(long Contexts, long DetailBytes);

    /// <summary>Carries access point data.</summary>
    public sealed record AccessPoint(long Seq, string EventId, string? At);

    /// <summary>Carries focus data.</summary>
    public sealed record Focus(
        string Id,
        string Objective,
        long Revision,
        string Level,
        long DetailBytes,
        string Cue,
        long Visits,
        string LastUse,
        long Intervening,
        long Pending,
        List<AccessPoint> Accesses,
        List<string> Responsibilities);

    // Orientation needs a few cues. Avoid per-subject access and obligation queries here.
    internal const int RecentSubjects = 12;

    internal static string Excerpt(string text, int limit) =>
        text.Length <= limit ? text : string.Concat(text.EnumerateRunes().Take(limit)) + "…";

    internal static T[] RecentTurns<T>(IEnumerable<T> history)
    {
        int budget = Math.Min(Capacity.Current.ValueBytes, Capacity.Current.RequestBytes) / 3;
        return history.TakeWhile(
            turn =>
                 (budget -= JsonSerializer.SerializeToUtf8Bytes(
                     turn).Length) >= 0).Reverse().ToArray();
    }
}
