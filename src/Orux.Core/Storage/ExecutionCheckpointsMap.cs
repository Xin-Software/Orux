namespace Orux.Core.Storage;

/// <summary>Defines storage operations for execution checkpoints.</summary>
public abstract class ExecutionCheckpointsMap
{
    /// <summary>Gets body by run.</summary>
    public abstract object? GetBodyByRun(string run);
    /// <summary>Creates checkpoint.</summary>
    public abstract int CreateCheckpoint(string run, string body);
    /// <summary>Replaces checkpoint.</summary>
    public abstract int ReplaceCheckpoint(string run, string body, long expected);
}
