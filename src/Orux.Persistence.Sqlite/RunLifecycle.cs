using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class RunCommands
{
    /// <summary>Indicates whether the run still matches the current execution policy.</summary>
    public bool PolicyCurrent(Run run)
    {
        lock (writer.Sync)
        {
            if (!Calls.InvocationPolicyCurrent(run.RunId) || !(
                Catalog.Builtins.GetValueOrDefault(run.Workflow) == run.WorkflowVersion
                || Catalog.Known(run.WorkflowVersion)
            ))
                return false;
            if (!Tools.HasProviderSnapshot(run.RunId))
                return false;
            return writer.Execution.Runs.GetRevisionByRun(run.RunId) as string ==
                Catalog.RunPolicyRevision
                    && Tools.ProviderSnapshotCurrent(run.RunId);
        }
    }

    /// <inheritdoc />
    public Run? Prior(string owner, string key, string fingerprint) =>
        reader.Prior(owner, key, fingerprint);

    /// <inheritdoc />
    public Run Get(string owner, string id) => reader.Get(owner, id);

    /// <summary>Lists runs for the owner.</summary>
    public List<Run> List(string owner)
    {
        lock (writer.Sync)
            return writer.Execution.Runs.List(owner)
                .Select(r => ReadRun(r) with { ResultOmitted = r.Omitted }).ToList();
    }

    /// <summary>Requests cancellation of a run owned by the caller.</summary>
    public Run Cancel(string owner, string id) => writer.Write(
        () =>
    {
        Run run = Get(owner, id);
        if (run.State is "queued" or "running" or "resuming" or "suspended")
        {
            Change(id, run.State == "queued" ? "cancelled" : "cancelling");
            CloseInteraction(id, "cancelled");
        }
        Run result = Get(owner, id);
        if (result.State == "cancelling")
            writer.AfterCommit(() => Active.Signal(id));
        return result;
    });

    /// <summary>Lists decisions that match the supplied filters.</summary>
    public List<Decision> Interactions(string owner, string? id = null, string? run = null)
    {
        lock (writer.Sync)
            return Blocks.Questions(
                owner,
                id,
                run).OrderByDescending(
                    i => i.State == "pending").ThenBy(
                        i => i.CreatedAt).ToList();
    }

    /// <summary>Records a response to a pending decision.</summary>
    public Decision Respond(
        string owner,
        string id,
        string response,
        long revision,
        string key) => writer.Write(
            () =>
    {
        Catalog.Secrets.Reject(response);
        Decision interaction = Interactions(
            owner,
            id).SingleOrDefault() ?? throw new ApiError(
                404,
                "unknown_interaction");
        if (interaction.State == "resolved"
            && interaction.Response == response
            && revision == 1
            && writer.Execution.BlockQuestions.ReadRespond(id, owner) as string == key)
            return interaction;
        if (interaction.State != "pending" || revision != 1 || DateTimeOffset.Parse(
            interaction.ExpiresAt) <= DateTimeOffset.UtcNow)
            throw new ApiError(
                409,
                "interaction_closed_or_stale");
        ValidateResponse(interaction, response);
        writer.Execution.BlockQuestions.UpdateRespond(id, response, key, owner);
        writer.DescendantProjectionChanged(interaction.RunId);
        if ((string?)writer.Execution.Runs.GetStateById(interaction.RunId) == "suspended")
            Change(
                interaction.RunId,
                "resuming");
        return Blocks.Questions(owner, id, null).Single();

    });

    /// <summary>Claims the next dispatchable run and returns its prompt.</summary>
    public (Run Run, string Prompt)? Next() => Claim(false);

    /// <inheritdoc/>
    public (Run Run, string Prompt)? NextForeground() => Claim(true, false);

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
        Claim(false, discovery);

    private void ExpireExecutions()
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

    private (Run Run, string Prompt)? Claim(
        bool foreground,
        bool? discovery = null) => writer.Write<(Run, string)?>(
            () =>
    {
        ExpireExecutions();
        (Run Run, string Prompt) next = writer.Execution.Runs.Claim(
                            foreground,
                            discovery,
                            writer.Usage.OperatingHolds.ReadClaim() == null
            || accounting.OpenForNewWork())
            .Select(r => (Run: ReadRun(r), Prompt: r.Prompt)).SingleOrDefault();
        if (next.Run == null || !Budget.ReleaseExecution(next.Run))
            return null;
        Tools.Acquire(next.Run.RunId);
        if (
            next.Run.State == "queued"
            || next.Run.State == "resuming"
            && (
                Catalog.DesignFor(next.Run.WorkflowVersion) != null
                || writer.Execution.Invocations.ReadClaim(next.Run.RunId) != null))
        {
            Change(next.Run.RunId, "running");
            next.Run = next.Run with { State = "running" };
        }
        writer.Execution.Dispatching.InsertClaim(next.Run.RunId);
        return next;
    });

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
        writer.Write(
            () =>
        {
            writer.Execution.Dispatching.DeleteRelease(run);
            Tools.ReleaseIfIdle(Calls.TraceParent(run).Root);
            return 0;
        });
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

    private static void ValidateResponse(Decision interaction, string response)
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
        ExecutionLifecycle.RunningRecoveries();

    /// <summary>Lists runs in the suspended state.</summary>
    public List<Run> Suspended() =>
        ExecutionLifecycle.Suspended();

    /// <summary>Records a state observed by the dispatcher.</summary>
    public void Observe(Run run, string state, JsonElement? result = null) =>
        ExecutionLifecycle.Observe(run, state, result);

    /// <summary>Marks a run for resumption after a native operation.</summary>
    public void ResumeOperation(string run) =>
        ExecutionLifecycle.ResumeOperation(run);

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
