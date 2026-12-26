namespace Orux.Core.Storage;

internal abstract class FocusPinsMap
{
    internal sealed class RouteFocusRow
    {
        internal string Focus { get; init; } = null!;
        internal string Objective { get; init; } = null!;
    }

    internal abstract object? GetFocusByEvent(string eventId);
    internal abstract object? GetObjectiveByEvent(string eventId);
    internal abstract long? HasEvent(string eventId);
    internal abstract object? ReadFitAttention(string? current);
    internal abstract long? ReadHasExplicitRoute(string eventId);
    internal abstract long? ReadRetainEpisode(string eventId, string runId);
    internal abstract object? ReadRoute(string eventId);
    internal abstract long? ReadSelectedSubject(string eventId, string id, string? runId);
    internal abstract long? ReadVerifyReplacement(string id, string? activeEvent);
    internal abstract List<RouteFocusRow> RouteFocus(string eventId);
    internal abstract int InsertPinFocus(string eventArg, string objective, string fallback);
    internal abstract int InsertPinFollowup(string eventArg, string? focus, string? objective);
    internal abstract int UpdateAttend(string? selectedRun, string eventId);
    internal abstract int UpdateCheckpointExperience(string eventId);
    internal abstract int UpdatePinSelection(
        string eventId,
        string id,
        string objective,
        string? runId);
    internal abstract int UpdateRecallStimulus(string? selectedRun, string eventId);
}
