using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    /// <summary>Indicates whether the run still matches the current execution policy.</summary>
    public bool PolicyCurrent(Run run)
    {
        lock (writer.Sync)
        {
            if (!InvocationPolicyCurrent(run.RunId) || !(
                Catalog.Builtins.GetValueOrDefault(run.Workflow) == run.WorkflowVersion
                || Catalog.Known(run.WorkflowVersion)
            ))
                return false;
            if (!HasProviderSnapshot(run.RunId))
                return false;
            return writer.Execution.Policies.GetRevisionByRun(run.RunId) as string ==
                Catalog.RunPolicyRevision
                    && ProviderSnapshotCurrent(run.RunId);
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
            QueueObjective(admitted);
        return admitted;
    });

    private Run InsertRun(string owner, Submission input)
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
            input.Fingerprint);
        if (input.GrantId != null)
            BindGrant(input, id);
        if (input.BrainEvent != null)
        {
            PinExecutionLimits(id);
            AttachActivation(input, id);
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
            SaveScope(id, "", grants);
        SaveProviderSnapshot(id, owner);
        writer.Execution.Policies.InsertRun(id, Catalog.RunPolicyRevision);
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
                Reason = writer.Execution.Reasons.ReadGet(id, run.State) as string,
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
            return Questions(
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
        return Questions(owner, id, null).Single();

    });

    /// <summary>Claims the next dispatchable run and returns its prompt.</summary>
    public (Run Run, string Prompt)? Next() => Claim(false);

    /// <inheritdoc/>
    public (Run Run, string Prompt)? NextForeground() => Claim(true, false);

    private readonly TaskCompletionSource discoveryReady = new(
        TaskCreationOptions.RunContinuationsAsynchronously);

    Task IDiscoveryDispatch.WaitForDiscovery(CancellationToken token)
    {
        lock (writer.Sync)
            if (DiscoveryRevision() != null)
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
            writer.Execution.Reasons.InsertCompleteRun(run.Id);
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
        if (next.Run == null || !ReleaseExecution(next.Run))
            return null;
        Acquire(next.Run.RunId);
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
    private void Wake()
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
            ReleaseIfIdle(TraceParent(run).Root);
            return 0;
        });
    }

    /// <summary>Lists runs marked as running when recovery begins.</summary>
    public List<Run> RunningRecoveries()
    {
        lock (writer.Sync)
            return writer.Execution.Runs.RunningRecoveries().Select(ReadRun).ToList();
    }

    /// <summary>Lists runs in the suspended state.</summary>
    public List<Run> Suspended()
    {
        lock (writer.Sync)
            return writer.Execution.Runs.Suspended().Select(ReadRun).ToList();
    }

    /// <summary>Records a state observed by the dispatcher.</summary>
    public void Observe(Run run, string state, JsonElement? result = null) => writer.Write(
        () =>
    {
        if ((string?)writer.Execution.Runs.GetStateById(run.RunId) != run.State)
            return 0;
        if (state == "completed")
            (state, result) = CompleteRun(run, result);
        string? json = result is { } value
            ? JsonSerializer.Serialize(Catalog.Secrets.Redact(value)) : null;
        Change(run.RunId, state, json);
        if (state is "uncertain" or "failed" or "interrupted")
            CloseInteraction(run.RunId, "invalidated");
        // Manual reconciliation has no dispatcher to release the checkout.
        if (run.State is "uncertain" or "interrupted")
            ReleaseIfIdle(TraceParent(run.RunId).Root);
        return 0;
    });

    /// <summary>Marks a run for resumption after a native operation.</summary>
    public void ResumeOperation(string run) => writer.Write(
        () =>
    {
        if (writer.Execution.Runs.GetStateById(run)
            is string state && state is "suspended" or "running")
            Change(
                run,
                "resuming");
        return 0;
    });

    private void CloseInteraction(string run, string state)
    {
        if (writer.Execution.BlockQuestions.UpdateCloseInteraction(run, state) > 0)
            writer.DescendantProjectionChanged(run);
    }

    private void Change(string id, string state, string? result = null)
    {
        writer.Execution.Runs.UpdateChange(id, state, result, Now());
        if (state == "cancelling" || IsTerminal(state) && state != "completed")
        {
            CancelChildren(id);
        }
        if (IsTerminal(state))
            NotifyCaller(id, state);
        if (state is "resuming" or "cancelling" or "suspended")
            writer.AfterCommit(Wake);
        Observability.Transitions.Add(1, new KeyValuePair<string, object?>("state", state));
        writer.ChildProjectionChanged(id);
        if (state == "suspended" || IsTerminal(state))
            NotifySubscribers(id);
        if (state == "uncertain")
            writer.SessionQueueChanged(id);
    }

    private void NotifyCaller(string id, string state)
    {
        if (writer.Execution.Invocations.ReadNotifyCaller(id) is string parent)
        {
            string? parentState =
                writer.Execution.Runs.GetStateById(parent) as string;
            if (state is ("uncertain" or "interrupted") && parentState is ("failed" or "cancelled"))
                Change(parent, "uncertain");
            else if (parentState == "suspended")
                Change(parent, "resuming");
        }
    }

    private static JsonElement? ReadResult(string? result) =>
        result == null ? null : JsonSerializer.Deserialize<JsonElement>(result);

    private static Run ReadRun(RunsMap.RunRow r) => new(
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

    private static string Now() => DateTimeOffset.UtcNow.ToString("O");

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

    private void CheckEnvironmentRevision(string owner, string environment, string session)
    {
        string? revision =
            writer.Session.SessionEnvironments.GetRevisionBySession(session) as string;
        if (environment is ":host" or ":sandbox"
            && RequireProfile(environment[1..]).Revision == revision)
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
            && writer.Brain.BrainSessions.HasSession(input.SessionId) != null)
            throw new ApiError(403, "protected_brain_session");
        RunSession session = Session(owner, input.SessionId);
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

    private (string State, JsonElement? Result) CompleteRun(Run run, JsonElement? result)
    {
        if (!ValidOutput(run.RunId, result?.GetRawText()))
        {
            writer.Execution.Reasons.InsertCompleteRunRun(run.RunId);
            return ("failed", null);
        }
        if (RemainingAge(run) <= TimeSpan.Zero)
        {
            string state = Ambiguous(run.RunId) ? "uncertain" : "failed";
            writer.Execution.Reasons.InsertCompleteRun(run.RunId);
            return (state, null);
        }
        if (writer.Execution.Runs.GetSessionById(run.RunId) is string)
            PublishContext(run.RunId);
        return ("completed", result);
    }

    private static bool IsTerminal(string state) => state switch
    {
        "completed" or "cancelled" or "failed" => true,
        "interrupted" or "uncertain" => true,
        _ => false,
    };

    private void CancelChildren(string id)
    {
        foreach ((string Id, string State) child in writer.Execution.Invocations.CancelChildren(id)
            .Select(r => (Id: r.Child, State: r.State)).ToList())
        {
            CloseInteraction(child.Id, "cancelled");
            Change(child.Id, child.State == "queued" ? "cancelled" : "cancelling");
            writer.AfterCommit(() => Active.Signal(child.Id));
        }
    }
}
