namespace Orux.Core.Storage;

/// <summary>Defines storage operations for focus pins.</summary>
public abstract class FocusPinsMap
{
    /// <summary>Projects route focus data from focus pins.</summary>
    public sealed class RouteFocusRow
    {
        /// <summary>Gets the focus.</summary>
        public string Focus { get; init; } = null!;
        /// <summary>Gets the objective.</summary>
        public string Objective { get; init; } = null!;
    }

    /// <summary>Gets focus by event.</summary>
    public abstract object? GetFocusByEvent(string eventId);
    /// <summary>Gets objective by event.</summary>
    public abstract object? GetObjectiveByEvent(string eventId);
    /// <summary>Checks for matching event records in focus pins.</summary>
    public abstract long? HasEvent(string eventId);
    /// <summary>Reads focus pins data for fit attention.</summary>
    public abstract object? ReadFitAttention(string? current);
    /// <summary>Reads focus pins data for has explicit route.</summary>
    public abstract long? ReadHasExplicitRoute(string eventId);
    /// <summary>Reads focus pins data for retain episode.</summary>
    public abstract long? ReadRetainEpisode(string eventId, string runId);
    /// <summary>Reads focus pins data for route.</summary>
    public abstract object? ReadRoute(string eventId);
    /// <summary>Reads focus pins data for selected subject.</summary>
    public abstract long? ReadSelectedSubject(string eventId, string id, string? runId);
    /// <summary>Reads focus pins data for verify replacement.</summary>
    public abstract long? ReadVerifyReplacement(string id, string? activeEvent);
    /// <summary>Returns route focus for focus pins.</summary>
    public abstract List<RouteFocusRow> RouteFocus(string eventId);
    /// <summary>Inserts focus pins data for pin focus.</summary>
    public abstract int InsertPinFocus(string eventArg, string objective, string fallback);
    /// <summary>Inserts focus pins data for pin followup.</summary>
    public abstract int InsertPinFollowup(string eventArg, string? focus, string? objective);
    /// <summary>Updates focus pins data for attend.</summary>
    public abstract int UpdateAttend(string? selectedRun, string eventId);
    /// <summary>Updates focus pins data for checkpoint experience.</summary>
    public abstract int UpdateCheckpointExperience(string eventId);
    /// <summary>Updates focus pins data for pin selection.</summary>
    public abstract int UpdatePinSelection(
        string eventId,
        string id,
        string objective,
        string? runId);
    /// <summary>Updates focus pins data for recall stimulus.</summary>
    public abstract int UpdateRecallStimulus(string? selectedRun, string eventId);
}
