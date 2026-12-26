using static Orux.Persistence.Sqlite.SqliteRunLifecycle;
using Orux.Application;
using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteRunLifecycle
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

internal sealed record InteractionsQuery(
    string Owner,
    string? Id,
    string? Run)
    : IQuery<List<Decision>>;

internal sealed class InteractionsHandler(
    SqliteWriteContext writer,
    SqliteBlockState Blocks)
    : QueryHandler<InteractionsQuery, List<Decision>>
{
    /// <inheritdoc />
    protected override List<Decision> Execute(InteractionsQuery message)
    {
        lock (writer.Sync)
            return Blocks.Questions(
                message.Owner,
                message.Id,
                message.Run).OrderByDescending(
                    i => i.State == "pending").ThenBy(
                        i => i.CreatedAt).ToList();
    }
}

internal sealed record RespondToInteractionCommand(
    string Owner,
    string Id,
    string Response,
    long Revision,
    string Key)
    : ICommand<Decision>;

internal sealed class RespondToInteractionHandler(
    Catalog Catalog,
    SqliteWriteContext writer,
    SqliteBlockState Blocks,
    SqliteRunLifecycle ledger)
    : CommandHandler<RespondToInteractionCommand, Decision>
{
    /// <inheritdoc />
    protected override Decision Execute(RespondToInteractionCommand message)
    {
        string owner = message.Owner;
        string id = message.Id;
        string response = message.Response;
        Catalog.Secrets.Reject(response);
        Decision interaction = ledger.Interactions(
            owner,
            id).SingleOrDefault() ?? throw new ApiError(
                404,
                "unknown_interaction");
        if (interaction.State == "resolved"
            && interaction.Response == response
            && message.Revision == 1
            && writer.Execution.BlockQuestions.ReadRespond(id, owner) as string == message.Key)
            return interaction;
        if (interaction.State != "pending" || message.Revision != 1 || DateTimeOffset.Parse(
            interaction.ExpiresAt) <= DateTimeOffset.UtcNow)
            throw new ApiError(
                409,
                "interaction_closed_or_stale");
        ValidateResponse(interaction, response);
        writer.Execution.BlockQuestions.UpdateRespond(id, response, message.Key, owner);
        writer.DescendantProjectionChanged(interaction.RunId);
        if ((string?)writer.Execution.Runs.GetStateById(interaction.RunId) == "suspended")
            ledger.Change(
                interaction.RunId,
                "resuming");
        return Blocks.Questions(owner, id, null).Single();
    }
}

internal sealed record ClaimCommand(bool Foreground, bool? Discovery)
    : ICommand<(Run, string)?>;

internal sealed class ClaimHandler(
    SqliteWriteContext writer,
    SqliteAccounting accounting,
    BudgetPolicy Budget,
    SqliteToolOperations Tools,
    Catalog Catalog,
    SqliteRunLifecycle ledger)
    : CommandHandler<ClaimCommand, (Run, string)?>
{
    /// <inheritdoc />
    protected override (Run, string)? Execute(ClaimCommand message)
    {
        ledger.ExpireExecutions();
        (Run Run, string Prompt) next = writer.Execution.Runs.Claim(
                            message.Foreground,
                            message.Discovery,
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
            ledger.Change(next.Run.RunId, "running");
            next.Run = next.Run with { State = "running" };
        }
        writer.Execution.Dispatching.InsertClaim(next.Run.RunId);
        return next;
    }
}

internal sealed record ReleaseCommand(string Run)
    : ICommand<int>;

internal sealed class ReleaseHandler(
    SqliteWriteContext writer,
    SqliteToolOperations Tools,
    WorkflowCalls Calls)
    : CommandHandler<ReleaseCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ReleaseCommand message)
    {
        string run = message.Run;
        writer.Execution.Dispatching.DeleteRelease(run);
        Tools.ReleaseIfIdle(Calls.TraceParent(run).Root);
        return 0;
    }
}
