namespace Orux.Application.Ledger;

internal sealed partial class EventIngressStore
{
    /// <summary>Records a callback and makes the delegated run due for dispatch.</summary>
    public void WakeExternal(string id, string run, string digest) =>
        _ = writer.Commands.Send<WakeExternalCommand, int>(
            new WakeExternalCommand(id, run, digest)).Value;

    /// <summary>Records an incoming event and resumes its target run if suspended.</summary>
    public void ReceiveEvent(string id, string run, string value, string digest) =>
        _ = writer.Commands.Send<ReceiveEventCommand, int>(
            new ReceiveEventCommand(id, run, value, digest)).Value;

    /// <summary>Indicates whether an event receipt exists for the run.</summary>
    public bool HasEventReceipt(string run) =>
        writer.Queries.Get<HasEventReceiptQuery, bool>(
            new HasEventReceiptQuery(run)).Value;

    /// <summary>Returns the stored event value for the run.</summary>
    public string EventValue(string run) =>
        writer.Queries.Get<EventValueQuery, string>(
            new EventValueQuery(run)).Value;
}
