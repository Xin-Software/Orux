namespace Orux.Application.Persistence;

/// <summary>Reads external operation projections.</summary>
public interface IExternalOperationReader
{
    /// <summary>Returns resolved for resolutions.</summary>
    List<ResolvedProjection> Resolved(string run);
    /// <summary>Gets event by run.</summary>
    string? GetEventByRun(string run);
    /// <summary>Gets value by run.</summary>
    string? GetValueByRun(string run);
    /// <summary>Reads inbox data for receive event.</summary>
    string? ReadReceiveEventInbox(string id);
    /// <summary>Reads execution catalog data for record environments.</summary>
    string? ReadRecordEnvironments();
}

/// <summary>Persists external operation changes in the command transaction.</summary>
public interface IExternalOperationStore : IExternalOperationReader
{
    /// <summary>Write resolution.</summary>
    void WriteResolution(
        string run,
        string type,
        string resourceId,
        string revision);
    /// <summary>Receive event.</summary>
    void ReceiveEvent(
        string eventArg,
        string run,
        string value,
        string digest);
    /// <summary>Record environments.</summary>
    int RecordEnvironments(string? resources);
    /// <summary>Record environment changes.</summary>
    void RecordEnvironmentChanges(string revision, string previous);
}
