namespace Orux.Core.Storage;

/// <summary>Defines storage operations for work checkpoints.</summary>
public abstract class WorkCheckpointsMap
{
    /// <summary>Projects current checkpoint data from work checkpoints.</summary>
    public sealed class CurrentCheckpointRow
    {
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
        /// <summary>Gets the body.</summary>
        public string Body { get; init; } = null!;
        /// <summary>Gets the position.</summary>
        public long Position { get; init; }
    }

    /// <summary>Returns current checkpoint for work checkpoints.</summary>
    public abstract List<CurrentCheckpointRow> CurrentCheckpoint(
        string conversationId,
        string? route);
    /// <summary>Inserts work checkpoints data for save checkpoint.</summary>
    public abstract int InsertSaveCheckpoint(string eventId);
}
