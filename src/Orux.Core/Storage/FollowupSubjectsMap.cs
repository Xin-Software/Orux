namespace Orux.Core.Storage;

internal abstract class FollowupSubjectsMap
{
    internal sealed class OriginRow
    {
        internal string? Focus { get; init; }
        internal string? Objective { get; init; }
        internal string Event { get; init; } = null!;
        internal string Source { get; init; } = null!;
        internal bool Archived { get; init; }
    }

    internal abstract List<OriginRow> Origin(string key, string thread);
    internal abstract int InsertCaptureSubject(string work, string run);
}
