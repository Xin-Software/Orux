namespace Orux.Core.Storage;

/// <summary>Defines storage operations for callbacks.</summary>
public abstract class CallbacksMap
{
    /// <summary>Counts run.</summary>
    public abstract object? CountRun(string run);
    /// <summary>Reads callbacks data for wake external.</summary>
    public abstract object? ReadWakeExternal(string id);
    /// <summary>Inserts callbacks data for wake external.</summary>
    public abstract int InsertWakeExternal(string eventArg, string run, string digest);
}
