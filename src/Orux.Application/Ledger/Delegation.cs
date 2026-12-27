namespace Orux.Application.Ledger;

/// <summary>Provides event ingress store operations.</summary>
public sealed partial class EventIngressStore
{
    /// <summary>Records a changed checkpoint for a delegated run.</summary>
    public void ObserveCheckpoint(string run, string? checkpoint) =>
        _ = writer.Commands.Send<ObserveCheckpointCommand, int>(
            new ObserveCheckpointCommand(run, checkpoint)).Require();

    /// <summary>Gets the external operation status visible to the run owner.</summary>
    public object ExternalStatus(string owner, string run) =>
        writer.Queries.Get<ExternalStatusQuery, object>(
            new ExternalStatusQuery(owner, run)).Require();

    /// <summary>Records an external operation intent and returns its unique key.</summary>
    public string CreateExternalIntent(string run, string revision) =>
        writer.Commands.Send<CreateExternalIntentCommand, string>(
            new CreateExternalIntentCommand(run, revision)).Require();

    /// <summary>Returns whether the run has a recorded external operation intent.</summary>
    public bool HasExternalIntent(string run) =>
        writer.Queries.Get<HasExternalIntentQuery, bool>(
            new HasExternalIntentQuery(run)).Require();

    /// <summary>Records the external operation identifier returned on acceptance.</summary>
    public void ExternalAccepted(string run, string id) =>
        _ = writer.Commands.Send<ExternalAcceptedCommand, int>(
            new ExternalAcceptedCommand(run, id)).Require();

    /// <summary>Claims the next external operation due for a status poll.</summary>
    public (Run Run, string Id, string Revision)? DueExternal() =>
        writer.Commands.Send<DueExternalCommand, (Run, string, string)?>(
            new DueExternalCommand()).Require();

    /// <summary>Records external cancellation and starts cancelling a suspended run.</summary>
    public void ExternalCancelled(string run) =>
        _ = writer.Commands.Send<ExternalCancelledCommand, int>(
            new ExternalCancelledCommand(run)).Require();

    /// <summary>Resolves the run cancellation outcome from remote evidence.</summary>
    public string CancellationOutcome(string run) =>
        writer.Queries.Get<CancellationOutcomeQuery, string>(
            new CancellationOutcomeQuery(run)).Require();

    /// <summary>Records an external failure and starts cancelling a suspended run.</summary>
    public void ExternalFailed(string run) => _ = writer.Commands.Send<ExternalFailedCommand, int>(
            new ExternalFailedCommand(run)).Require();

    /// <summary>Returns whether a remote failure is recorded for the run.</summary>
    public bool KnownRemoteFailure(string run) =>
        writer.Queries.Get<KnownRemoteFailureQuery, bool>(
            new KnownRemoteFailureQuery(run)).Require();

    /// <summary>Persists a delegated result and marks a suspended run ready to resume.</summary>
    public void ExternalReady(string run, string value) =>
        _ = writer.Commands.Send<ExternalReadyCommand, int>(
            new ExternalReadyCommand(run, value)).Require();

    /// <summary>Returns whether the run has a persisted delegated result.</summary>
    public bool HasDelegatedResult(string run) =>
        writer.Queries.Get<HasDelegatedResultQuery, bool>(
            new HasDelegatedResultQuery(run)).Require();

    /// <summary>Reads the persisted delegated result for the run.</summary>
    public string DelegatedResult(string run) =>
        writer.Queries.Get<DelegatedResultQuery, string>(
            new DelegatedResultQuery(run)).Require();
}
