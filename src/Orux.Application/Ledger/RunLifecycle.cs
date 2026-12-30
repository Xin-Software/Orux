using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerRunLifecycle
{
    /// <summary>Lists decisions that match the supplied filters.</summary>
    public List<Decision> Interactions(string owner, string? id = null, string? run = null) =>
        queries.Get<InteractionsQuery, List<Decision>>(
            new InteractionsQuery(owner, id, run)).Require();

    /// <summary>Records a response to a pending decision.</summary>
    public Decision Respond(
        string owner,
        string id,
        string response,
        long revision,
        string key) => commands.Send<RespondToInteractionCommand, Decision>(
            new RespondToInteractionCommand(owner, id, response, revision, key)).Require();

    /// <summary>Claims the next dispatchable run and returns its prompt.</summary>
    public (Run Run, string Prompt)? Next() => commands.Send<ClaimCommand, (Run, string)?>(
        new ClaimCommand(false, Discovery: null)).Require();

    /// <inheritdoc/>
    public (Run Run, string Prompt)? NextForeground() =>
        commands.Send<ClaimCommand, (Run, string)?>(new ClaimCommand(true, false)).Require();

    Task IDiscoveryDispatch.WaitForDiscovery(CancellationToken token)
    {
        lock (synchronization.Sync)
            if (discoveryQueue.DiscoveryRevision() != null)
                runSignals.SignalDiscovery();
        return runSignals.WaitForDiscovery(token);
    }

    (Run Run, string Prompt)? IDiscoveryDispatch.NextDiscoveryRun(bool discovery) =>
        commands.Send<ClaimCommand, (Run, string)?>(
            new ClaimCommand(false, discovery)).Require();

    /// <summary>Waits until work is available for dispatch.</summary>
    public Task WaitForWork(
        CancellationToken token) =>
        runSignals.WaitForWork(token);

    /// <summary>Releases the dispatcher claim for the run.</summary>
    public void Release(string run)
    {
        _ = commands.Send<ReleaseCommand, int>(
            new ReleaseCommand(run)).Require();
    }

    internal static JsonElement? ReadResult(string? result) =>
        result == null ? null : JsonSerializer.Deserialize<JsonElement>(result);

    internal static string Now() => DateTimeOffset.UtcNow.ToString("O");

    internal static void ValidateResponse(Decision interaction, string response)
    {
        if (interaction.ResponseSchema is { } schema)
        {
            try
            {
                ValueSchema.Compile(schema).Validate(
                    JsonSerializer.Deserialize<JsonElement>(response),
                        "response",
                        Capacity.Current);
            }
            catch (Exception e) when (e is InvalidDataException or JsonException)
            {
                throw new ApiError(422, "Response does not match its declared schema.");
            }
        }
        if (interaction.Options.Length != 0 && !interaction.Options.Contains(response))
            throw new ApiError(
                422,
                "invalid_choice");
    }

    internal static bool IsTerminal(string state) => Domain.Runs.Run.IsTerminal(state);

    /// <summary>Lists runs marked as running when recovery begins.</summary>
    public List<Run> RunningRecoveries() =>
        queries.Get<RunningRecoveriesQuery, List<Run>>(new()).Require();

    /// <summary>Lists runs in the suspended state.</summary>
    public List<Run> Suspended() =>
        queries.Get<SuspendedQuery, List<Run>>(new SuspendedQuery()).Require();

    /// <summary>Records a state observed by the dispatcher.</summary>
    public void Observe(Run run, string state, JsonElement? result = null) =>
        _ = commands.Send<ObserveCommand, int>(new(run, state, result)).Require();

    /// <summary>Marks a run for resumption after a native operation.</summary>
    public void ResumeOperation(string run) =>
        _ = commands.Send<ResumeOperationCommand, int>(
            new ResumeOperationCommand(run)).Require();

    Catalog IRunAdmission.Catalog => Catalog;
    RunSession IRunAdmission.Session(string owner, string id) => Sessions.Session(owner, id);
    string? IRunAdmission.Default(string owner) => Sessions.Default(owner);
    InvocationOrigin IRunDispatch.TraceParent(string run) => invocationHistory.TraceParent(run);
    bool IRunDispatch.HasAttempts(string run) => Records.HasAttempts(run);
    bool IRunDispatch.HasOpenAttempt(string run) => Records.HasOpenAttempt(run);
    bool IRunDispatch.HasExternalIntent(string run) => Events.HasExternalIntent(run);
    bool IRunDispatch.LocalUncertain(string run) => Tools.LocalUncertain(run);
    string IRunDispatch.CancellationOutcome(string run) => Events.CancellationOutcome(run);
}
