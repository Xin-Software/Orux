namespace Orux.Application.Ledger;

public sealed partial class EventIngressStore
{
    /// <summary>Records a callback and makes the delegated run due for dispatch.</summary>
    public void WakeExternal(string id, string run, string digest) =>
        _ = writer.Commands.Send<WakeExternalCommand, int>(
            new WakeExternalCommand(id, run, digest)).Require();

    /// <summary>Records an incoming event and resumes its target run if suspended.</summary>
    public void ReceiveEvent(string id, string run, string value, string digest) =>
        _ = writer.Commands.Send<ReceiveEventCommand, int>(
            new ReceiveEventCommand(id, run, value, digest)).Require();

    /// <summary>Indicates whether an event receipt exists for the run.</summary>
    public bool HasEventReceipt(string run) =>
        writer.Queries.Get<HasEventReceiptQuery, bool>(
            new HasEventReceiptQuery(run)).Require();

    /// <summary>Returns the stored event value for the run.</summary>
    public string EventValue(string run) =>
        writer.Queries.Get<EventValueQuery, string>(
            new EventValueQuery(run)).Require();
}
