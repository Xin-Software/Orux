namespace Orux.Core.Storage;

internal abstract class CallbacksMap
{
    internal abstract object? CountRun(string run);
    internal abstract object? ReadWakeExternal(string id);
    internal abstract int InsertWakeExternal(string eventArg, string run, string digest);
}
