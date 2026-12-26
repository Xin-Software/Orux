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

    /// <summary>Finds an existing run with the same admission key and fingerprint.</summary>
    public Run? Prior(string owner, string key, string fingerprint)
    {
        lock (writer.Sync)
        {
            (string Run, string Fingerprint) prior =
                writer.Execution.Runs.Prior(owner, key)
                    .Select(r => (Run: r.Id, Fingerprint: r.Fingerprint)).SingleOrDefault();
            if (prior.Run == null)
                return null;
            if (prior.Fingerprint != fingerprint)
                throw new ApiError(409, "idempotency_conflict");
            return Get(owner, prior.Run);
        }
    }

    /// <summary>Admits a run or returns its existing idempotent submission.</summary>
    public Run Admit(string owner, Submission input) => writer.Write(
        () =>
    {
        if (Prior(owner, input.Key, input.Fingerprint) is { } original)
            return original;
        CheckAdmission(owner, input);
        Run admitted = InsertRun(owner, input);
        if (input.BrainEvent == null)
            Budget.QueueObjective(admitted);
        return admitted;
    });

    internal Run InsertRun(string owner, Submission input)
    {
        Catalog.Access.Providers?.Refresh();
        string id = Guid.NewGuid().ToString("N");
        writer.Execution.Runs.InsertRun(
            id,
            owner,
            input.Key,
            input.Workflow,
            input.Version,
            input.Prompt,
            Now(),
            input.SessionId,
            input.Fingerprint,
            Catalog.RunPolicyRevision);
        if (input.GrantId != null)
            Access.BindGrant(input, id);
        if (input.BrainEvent != null)
        {
            Effort.PinExecutionLimits(id);
            Brain.AttachActivation(input, id);
        }
        if (input.SessionId != null)
            checkouts.Request(id, input.SessionId);
        if (Catalog.DesignFor(input.Version) is { Data: { } data })
        {
            foreach (
                WorkflowVariable? variable in data.Variables.Where(
                    v =>
                    input.SessionId == null
                    && v.InitialValue.ValueKind != JsonValueKind.Undefined
                    && v.Scope == "session"))
                writer.Execution.BlockValues.InsertRun(
                    id,
                    variable.Key,
                    variable.InitialValue.GetRawText());
        }

        if (Catalog.Access.For(owner) is { } grants)
            Tools.SaveScope(id, "", grants);
        Tools.SaveProviderSnapshot(id, owner);
        writer.Changed(id);
        writer.AfterCommit(Wake);
        return Get(owner, id);
    }

    /// <summary>Gets the requested run owned by the caller.</summary>
    public Run Get(string owner, string id)
    {
        lock (writer.Sync)
        {
            Run run =
                writer.Execution.Runs.Get(id, owner)
                    .Select(ReadRun).SingleOrDefault() ?? throw new ApiError(404, "unknown_run");
            return run with
            {
                Checkout = checkouts.Status(id),
                Reason = writer.Execution.Runs.CompletionReason(id, run.State),
            };
        }
    }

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

    private void CheckAdmission(string owner, Submission input)
    {
        if (Convert.ToInt64(
            writer.Execution.Runs.ReadCheckAdmission()) >= 256)
            throw new ApiError(429, "capacity");
        if (Convert.ToInt64(writer.Execution.Runs.Count()) >= 10000)
            throw new ApiError(429, "retained_run_capacity");
        CheckSession(owner, input);
    }

    private void CheckWithoutEnvironment(string version)
    {
        string? error = null;
        foreach (WorkflowRow row in Catalog.DesignFor(version)?.Rows ?? [])
        {
            foreach (string? key in (row.Tools ?? []).Append(row.ToolContract?.Binding))
            {
                if (key == null || Catalog.ToolResource(key)?.Capabilities is not ToolDescriptor
                    { Workspace: "environment" } tool)
                    continue;
                if (tool.Protocol == "command")
                    throw new ApiError(422, "shell_requires_environment");
                error = "tool_requires_environment";
            }
        }
        if (error != null)
            throw new ApiError(422, error);
    }

    internal void CheckEnvironmentRevision(string owner, string environment, string session)
    {
        string? revision =
            writer.Session.Sessions.GetRevisionBySession(session) as string;
        if (environment is ":host" or ":sandbox"
            && Brain.RequireProfile(environment[1..]).Revision == revision)
            return;
        if (!Catalog.Discover(owner).Any(
            r => r.Type == "environment" && r.Id == environment && r.Revision == revision))
            throw new ApiError(409, "environment_revision_changed");
    }

    private void CheckSession(string owner, Submission input)
    {
        if (input.SessionId == null)
        {
            CheckWithoutEnvironment(input.Version);
            return;
        }
        if (
            writer.Session.ChildSessions.HasSession(input.SessionId)
            != null
        )
            throw new ApiError(409, "delegated_session_requires_parent");
        if (input.BrainEvent == null
            && writer.Session.Sessions.HasSession(input.SessionId) != null)
            throw new ApiError(403, "protected_brain_session");
        RunSession session = Sessions.Session(owner, input.SessionId);
        if (session.EnvironmentId is { } environment)
            CheckEnvironmentRevision(owner, environment, session.SessionId);
        else
            CheckWithoutEnvironment(input.Version);
        if (
            session.Draft
                ? session.Workflow != input.Workflow || session.WorkflowVersion != input.Version
                : Catalog.Version(input.Workflow) != input.Version
        )
            throw new ApiError(409, "session_workflow_mismatch");
    }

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
        services.ExecutionLifecycle.RunningRecoveries();

    /// <summary>Lists runs in the suspended state.</summary>
    public List<Run> Suspended() =>
        services.ExecutionLifecycle.Suspended();

    /// <summary>Records a state observed by the dispatcher.</summary>
    public void Observe(Run run, string state, JsonElement? result = null) =>
        services.ExecutionLifecycle.Observe(run, state, result);

    /// <summary>Marks a run for resumption after a native operation.</summary>
    public void ResumeOperation(string run) =>
        services.ExecutionLifecycle.ResumeOperation(run);

    internal void Change(string id, string state, string? result = null) =>
        services.ExecutionLifecycle.Change(id, state, result);

    internal void CloseInteraction(string run, string state) =>
        services.ExecutionLifecycle.CloseInteraction(run, state);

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
