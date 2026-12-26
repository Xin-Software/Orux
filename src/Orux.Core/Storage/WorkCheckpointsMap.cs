namespace Orux.Core.Storage;

internal abstract class WorkCheckpointsMap
{
    internal sealed class CurrentCheckpointRow
    {
        internal string Event { get; init; } = null!;
        internal string Body { get; init; } = null!;
        internal long Position { get; init; }
    }

    internal abstract List<CurrentCheckpointRow> CurrentCheckpoint(
        string conversationId,
        string? route);
    internal abstract int InsertSaveCheckpoint(string eventId);
}
