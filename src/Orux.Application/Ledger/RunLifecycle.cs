using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerRunLifecycle
{
    /// <summary>Lists decisions that match the supplied filters.</summary>
    public List<Decision> Interactions(string owner, string? id = null, string? run = null) =>
        writer.Queries.Get<InteractionsQuery, List<Decision>>(
            new InteractionsQuery(owner, id, run)).Value;

    /// <summary>Records a response to a pending decision.</summary>
    public Decision Respond(
        string owner,
        string id,
        string response,
        long revision,
        string key) => writer.Commands.Send<RespondToInteractionCommand, Decision>(
            new RespondToInteractionCommand(owner, id, response, revision, key)).Value;

    /// <summary>Claims the next dispatchable run and returns its prompt.</summary>
    public (Run Run, string Prompt)? Next() => writer.Commands.Send<ClaimCommand, (Run, string)?>(
        new ClaimCommand(false, Discovery: null)).Value;

    /// <inheritdoc/>
    public (Run Run, string Prompt)? NextForeground() =>
        writer.Commands.Send<ClaimCommand, (Run, string)?>(new ClaimCommand(true, false)).Value;

    internal readonly TaskCompletionSource discoveryReady = new(
        TaskCreationOptions.RunContinuationsAsynchronously);

    Task IDiscoveryDispatch.WaitForDiscovery(CancellationToken token)
    {
        lock (writer.Sync)
            if (Discovery.DiscoveryRevision() != null)
                discoveryReady.TrySetResult();
        return discoveryReady.Task.WaitAsync(token);
    }

    (Run Run, string Prompt)? IDiscoveryDispatch.NextDiscoveryRun(bool discovery) =>
        writer.Commands.Send<ClaimCommand, (Run, string)?>(
            new ClaimCommand(false, discovery)).Value;

    internal void ExpireExecutions()
    {
        foreach ((string Id, string State) run in writer.Execution.Runs.ExpireExecutions(
                                DateTimeOffset.UtcNow.AddSeconds(
                                    -Limits.RunAgeSeconds).ToString("O"))
                                    .Select(r => (Id: r.Id, State: r.State)).ToList()
            )
        {
            writer.Execution.RecordTimeout(run.Id);
            CloseInteraction(run.Id, "expired");
            Change(run.Id, run.State == "queued" ? "failed" : "cancelling");
            writer.AfterCommit(() => Active.Signal(run.Id));
        }
        List<string> expired = writer.Execution.BlockQuestions.ExpireExecutions(Now());
        foreach (string id in expired)
        {
            CloseInteraction(id, "expired");
            writer.AfterCommit(() => Active.Signal(id));
            Change(id, "cancelling");
        }
    }

    /// <summary>Waits until work is available for dispatch.</summary>
    public Task WaitForWork(
        CancellationToken token) => wake.WaitAsync(
            TimeSpan.FromSeconds(1),
            token);
    private readonly Lock wakeLock = new();
    private bool disposed;
    private readonly SemaphoreSlim wake = new(0, 8);

    internal void Stop()
    {
        lock (wakeLock)
        {
            disposed = true;
            wake.Dispose();
        }
    }

    internal void Wake()
    {
        // Cancellation callbacks can race with commit notifications and disposal.
        lock (wakeLock)
            if (!disposed && wake.CurrentCount < 8)
                wake.Release();
    }

    /// <summary>Releases the dispatcher claim for the run.</summary>
    public void Release(string run)
    {
        _ = writer.Commands.Send<ReleaseCommand, int>(
            new ReleaseCommand(run)).Value;
    }

    internal static JsonElement? ReadResult(string? result) =>
        result == null ? null : JsonSerializer.Deserialize<JsonElement>(result);

    internal static Run ReadRun(RunsMap.RunRow r) => new(
        r.Id,
        r.Workflow,
        r.Version,
        r.State,
        r.Created,
        ReadResult(r.Result),
        r.Session)
    {
        Outcome = r.Outcome,
    };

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

    internal static bool IsTerminal(string state) => state switch
    {
        "completed" or "cancelled" or "failed" => true,
        "interrupted" or "uncertain" => true,
        _ => false,
    };

    /// <summary>Lists runs marked as running when recovery begins.</summary>
    public List<Run> RunningRecoveries() =>
        writer.Queries.Get<RunningRecoveriesQuery, List<Run>>(new RunningRecoveriesQuery()).Value;

    /// <summary>Lists runs in the suspended state.</summary>
    public List<Run> Suspended() =>
        writer.Queries.Get<SuspendedQuery, List<Run>>(new SuspendedQuery()).Value;

    /// <summary>Records a state observed by the dispatcher.</summary>
    public void Observe(Run run, string state, JsonElement? result = null) =>
        _ = writer.Commands.Send<ObserveCommand, int>(new ObserveCommand(run, state, result)).Value;

    /// <summary>Marks a run for resumption after a native operation.</summary>
    public void ResumeOperation(string run) =>
        _ = writer.Commands.Send<ResumeOperationCommand, int>(
            new ResumeOperationCommand(run)).Value;

    internal void Change(string id, string state, string? result = null) =>
        ExecutionLifecycle.Change(id, state, result);

    internal void CloseInteraction(string run, string state) =>
        ExecutionLifecycle.CloseInteraction(run, state);

    Catalog IRunAdmission.Catalog => Catalog;
    RunSession IRunAdmission.Session(string owner, string id) => Sessions.Session(owner, id);
    string? IRunAdmission.Default(string owner) => Sessions.Default(owner);
    InvocationOrigin IRunDispatch.TraceParent(string run) => Calls.TraceParent(run);
    bool IRunDispatch.HasAttempts(string run) => Records.HasAttempts(run);
    bool IRunDispatch.HasOpenAttempt(string run) => Records.HasOpenAttempt(run);
    bool IRunDispatch.HasExternalIntent(string run) => Events.HasExternalIntent(run);
    bool IRunDispatch.LocalUncertain(string run) => Tools.LocalUncertain(run);
    string IRunDispatch.CancellationOutcome(string run) => Events.CancellationOutcome(run);
}
