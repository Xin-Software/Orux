namespace Orux.Core.Storage;

/// <summary>Defines storage operations for inbox.</summary>
public abstract class InboxMap
{
    /// <summary>Gets event by run.</summary>
    public abstract object? GetEventByRun(string run);
    /// <summary>Gets value by run.</summary>
    public abstract object? GetValueByRun(string run);
    /// <summary>Reads inbox data for receive event.</summary>
    public abstract object? ReadReceiveEvent(string id);
    /// <summary>Inserts inbox data for receive event.</summary>
    public abstract int InsertReceiveEvent(
        string eventArg,
        string run,
        string value,
        string digest);
}
