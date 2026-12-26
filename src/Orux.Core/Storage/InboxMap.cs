namespace Orux.Core.Storage;

internal abstract class InboxMap
{
    internal abstract object? GetEventByRun(string run);
    internal abstract object? GetValueByRun(string run);
    internal abstract object? ReadReceiveEvent(string id);
    internal abstract int InsertReceiveEvent(
        string eventArg,
        string run,
        string value,
        string digest);
}
