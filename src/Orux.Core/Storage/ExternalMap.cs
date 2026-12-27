namespace Orux.Core.Storage;

/// <summary>Defines storage operations for external.</summary>
public abstract class ExternalMap
{
    /// <summary>Projects external status data from external.</summary>
    public sealed class ExternalStatusRow
    {
        /// <summary>Gets the remote.</summary>
        public string? Remote { get; init; }
        /// <summary>Gets the checkpoint.</summary>
        public string? Checkpoint { get; init; }
        /// <summary>Gets the revision.</summary>
        public string Revision { get; init; } = null!;
        /// <summary>Gets the polls.</summary>
        public int Polls { get; init; }
    }

    /// <summary>Returns external status for external.</summary>
    public abstract List<ExternalStatusRow> ExternalStatus(string run);
    /// <summary>Gets key by run.</summary>
    public abstract object? GetKeyByRun(string run);
    /// <summary>Gets value by run.</summary>
    public abstract object? GetValueByRun(string run);
    /// <summary>Reads external data for external input target.</summary>
    public abstract object? ReadExternalInputTarget(string run, string revision);
    /// <summary>Inserts external data for create external intent.</summary>
    public abstract int InsertCreateExternalIntent(
        string run,
        string key,
        string revision,
        string now);
    /// <summary>Updates external data for due external.</summary>
    public abstract int UpdateDueExternal(string runId, string due);
    /// <summary>Updates external data for external accepted.</summary>
    public abstract int UpdateExternalAccepted(string run, string id);
    /// <summary>Updates external data for external decision outcome.</summary>
    public abstract int UpdateExternalDecisionOutcome(string run, string due);
    /// <summary>Updates external data for external ready.</summary>
    public abstract int UpdateExternalReady(string run, string value);
}
