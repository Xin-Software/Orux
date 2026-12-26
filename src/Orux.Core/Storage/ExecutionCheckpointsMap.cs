namespace Orux.Core.Storage;

internal abstract class ExecutionCheckpointsMap
{
    internal abstract object? GetBodyByRun(string run);
    internal abstract int CreateCheckpoint(string run, string body);
    internal abstract int ReplaceCheckpoint(string run, string body, long expected);
}
