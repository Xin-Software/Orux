using System.Text.Json;
using Microsoft.Data.Sqlite;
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
            string expected = HasProviderSnapshot(run.RunId)
                ? Catalog.RunPolicyRevision : Catalog.PolicyRevision;
            return writer.Scalar(
                "SELECT revision FROM policies WHERE run=$0",
                run.RunId
            ) as string == expected && ProviderSnapshotCurrent(run.RunId);
        }
    }

    /// <summary>Finds an existing run with the same admission key and fingerprint.</summary>
    public Run? Prior(string owner, string key, string fingerprint)
    {
        lock (writer.Sync)
        {
            (string Run, string Fingerprint) prior = writer.Rows(
                "SELECT runs.id,fingerprint FROM admissions JOIN runs ON admissions.run=runs.id "
                    + "WHERE owner=$0 AND key=$1",
                r => (Run: r.GetString(0), Fingerprint: r.GetString(1)),
                owner,
                key
            ).SingleOrDefault();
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
        List<(string Id, string Workflow, string Version, string Prompt, string? Session)> prior =
            writer.Rows(
                "SELECT id,workflow,version,prompt,session FROM runs WHERE owner=$0 AND key=$1",
                r => (
                    Id: r.GetString(0),
                    Workflow: r.GetString(1),
                    Version: r.GetString(2),
                    Prompt: r.GetString(3),
                    Session: r.IsDBNull(4) ? null : r.GetString(4)
                ),
                owner,
                input.Key
            );
        if (prior.Count != 0)
        {
            (string Id, string Workflow, string Version, string Prompt, string? Session) p =
                prior[0];
            if (p.Workflow != input.Workflow || p.Version != input.Version
                || p.Prompt != input.Prompt || p.Session != input.SessionId)
                throw new ApiError(409, "idempotency_conflict");
            return Get(owner, p.Id);
        }
        CheckAdmission(owner, input);
        Run admitted = InsertRun(owner, input);
        if (input.BrainEvent == null)
            QueueObjective(admitted);
        return admitted;
    }
    );

    private Run InsertRun(string owner, Submission input)
    {
        Catalog.Access.Providers?.Refresh();
        string id = Guid.NewGuid().ToString("N");
        writer.Exec(
            "INSERT INTO runs(id,owner,key,workflow,version,prompt,state,created,result,session,"
                + "updated) VALUES($0,$1,$2,$3,$4,$5,'queued',$6,NULL,$7,$6)",
            id,
            owner,
            input.Key,
            input.Workflow,
            input.Version,
            input.Prompt,
            Now(),
            input.SessionId
        );
        if (input.GrantId != null)
            BindGrant(input, id);
        if (input.BrainEvent != null)
        {
            PinExecutionLimits(id);
            AttachActivation(input, id);
        }
        if (input.SessionId != null)
            checkouts.Request(id, input.SessionId);
        if (Catalog.DesignFor(input.Version) is { Data: { } data } graph)
        {
            foreach (
                WorkflowVariable? variable in data.Variables.Where(
                    v =>
                    input.SessionId == null
                    && v.InitialValue.ValueKind != JsonValueKind.Undefined
                    && (!graph.UsesExplicitScheduling || v.Scope == "session")
            ))
                writer.Exec(
                    "INSERT OR IGNORE INTO block_values(run,name,value) VALUES($0,$1,$2)",
                    id,
                    variable.Key,
                    variable.InitialValue.GetRawText()
                );
        }

        if (Catalog.Access.For(owner) is { } grants)
            SaveScope(id, "", grants);
        writer.Exec("INSERT INTO admissions VALUES($0,$1)", id, input.Fingerprint);
        SaveProviderSnapshot(id, owner);
        writer.Exec("INSERT INTO policies VALUES($0,$1)", id, Catalog.RunPolicyRevision);
        writer.Changed(id);
        writer.AfterCommit(Wake);
        return Get(owner, id);
    }

    /// <summary>Gets the requested run owned by the caller.</summary>
    public Run Get(string owner, string id)
    {
        lock (writer.Sync)
        {
            Run run = writer.Rows(
                $"SELECT {Columns} FROM runs WHERE id=$0 AND owner=$1",
                ReadRun,
                id,
                owner
            )
                .SingleOrDefault() ?? throw new ApiError(404, "unknown_run");
            return run with
            {
                Checkout = checkouts.Status(id),
                Reason = writer.Scalar(
                    $"""
                    SELECT reason FROM reasons WHERE run=$0
                    UNION ALL SELECT '{HeldReason}' FROM operating_holds
                    WHERE root=$0 AND released IS NULL AND $1='queued' LIMIT 1
                    """,
                    id,
                    run.State
                ) as string,
            };
        }
    }

    /// <summary>Lists runs for the owner.</summary>
    public List<Run> List(string owner)
    {
        lock (writer.Sync)
            return writer.Rows(
                $"""
                SELECT {Columns},omitted FROM (
                    SELECT id,workflow,version,state,created,session,
                        CASE WHEN octet_length(result) <= 65536 THEN result END AS result,
                        coalesce(octet_length(result) > 65536,0) AS omitted
                    FROM runs WHERE owner=$0 ORDER BY created DESC LIMIT 100
                ) AS runs ORDER BY created DESC
                """,
                r => ReadRun(r) with { ResultOmitted = r.GetBoolean(9) },
                owner
            );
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
    }
    );

    /// <summary>Lists decisions that match the supplied filters.</summary>
    public List<Decision> Interactions(string owner, string? id = null, string? run = null)
    {
        lock (writer.Sync)
            return Questions(
                owner,
                id,
                run
            ).OrderByDescending(
                i => i.State == "pending"
            ).ThenBy(
                i => i.CreatedAt
            ).ToList();
    }

    /// <summary>Records a response to a pending decision.</summary>
    public Decision Respond(
        string owner,
        string id,
        string response,
        long revision,
        string key
    ) => writer.Write(
        () =>
    {
        Catalog.Secrets.Reject(response);
        Decision interaction = Interactions(
            owner,
            id
        ).SingleOrDefault() ?? throw new ApiError(
            404,
            "unknown_interaction"
        );
        if (interaction.State == "resolved"
            && interaction.Response == response
            && revision == 1
            && writer.Scalar(
            "SELECT key FROM block_questions WHERE id=$0 AND actor=$1",
            id,
            owner
        ) as string == key)
            return interaction;
        if (interaction.State != "pending" || revision != 1 || DateTimeOffset.Parse(
            interaction.ExpiresAt
        ) <= DateTimeOffset.UtcNow)
            throw new ApiError(
            409,
            "interaction_closed_or_stale"
        );
        ValidateResponse(interaction, response);
        writer.Exec(
            "UPDATE block_questions SET answer=$1,state='resolved',key=$2,actor=$3 WHERE id=$0",
            id,
            response,
            key,
            owner
        );
        writer.DescendantProjectionChanged(interaction.RunId);
        if ((string?)writer.Scalar(
            "SELECT state FROM runs WHERE id=$0",
            interaction.RunId
        ) == "suspended")
            Change(
            interaction.RunId,
            "resuming"
        );
        return Questions(owner, id, null).Single();

    }
    );

    /// <summary>Claims the next dispatchable run and returns its prompt.</summary>
    public (Run Run, string Prompt)? Next() => Claim(false);

    /// <inheritdoc/>
    public (Run Run, string Prompt)? NextForeground() => Claim(true, false);

    private readonly TaskCompletionSource discoveryReady = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );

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
        foreach ((string Id, string State) run in writer.Rows(
            "SELECT id,state FROM runs WHERE coalesce((SELECT released FROM operating_holds "
                + "WHERE root=id),created)<$0 AND (state!='queued' OR NOT EXISTS(SELECT 1 "
                + "FROM operating_holds WHERE root=id AND released IS NULL)) "
                + "AND state IN ('queued','running',"
                + "'suspended','resuming') LIMIT 16",
            r => (Id: r.GetString(0), State: r.GetString(1)),
                    DateTimeOffset.UtcNow.AddSeconds(-Limits.RunAgeSeconds).ToString("O")
            )
            )
        {
            writer.Exec("INSERT OR IGNORE INTO reasons VALUES($0,'workflow_timeout')", run.Id);
            CloseInteraction(run.Id, "expired");
            Change(run.Id, run.State == "queued" ? "failed" : "cancelling");
            writer.AfterCommit(() => Active.Signal(run.Id));
        }
        List<string> expired = writer.Rows(
            "SELECT run FROM block_questions WHERE state='pending' AND expires<=$0 LIMIT 16",
            r => r.GetString(0),
            Now()
        );
        foreach (string id in expired)
        {
            CloseInteraction(id, "expired");
            writer.AfterCommit(() => Active.Signal(id));
            Change(id, "cancelling");
        }
    }

    private (Run Run, string Prompt)? Claim(
        bool foreground,
        bool? discovery = null
    ) => writer.Write<(Run, string)?>(
        () =>
    {
        ExpireExecutions();
        (Run Run, string Prompt) next = writer
            .Rows(
                $"SELECT {Columns},prompt FROM runs WHERE state IN "
                    + "('queued','running','resuming','cancelling') AND (state!='queued' OR "
                    + "id NOT IN (SELECT child FROM invocations WHERE armed=0)) AND "
                    + "(state!='cancelling' OR NOT orux_active_operation(id)) AND "
                    + "(state!='cancelling' OR NOT EXISTS(SELECT 1 FROM invocations i JOIN "
                    + "runs c ON c.id=i.child WHERE i.parent=runs.id AND i.child<>i.root "
                    + "AND c.state IN "
                    + "('running','resuming','queued','cancelling','suspended'))) AND id "
                    + "NOT IN (SELECT run FROM dispatching) AND NOT EXISTS(SELECT 1 FROM "
                    + "checkout_requests q JOIN checkouts c USING(resource) WHERE "
                    + "q.root=coalesce((SELECT root FROM invocations WHERE "
                    + "child=runs.id),runs.id) AND c.holder IS NOT NULL AND "
                    + "c.holder<>q.root) AND (NOT $0 OR id NOT IN (SELECT i.child "
                    + "FROM invocations i JOIN invocations d ON d.child=i.root "
                    + "WHERE d.root=d.child)) AND ($1 IS NULL OR $1=EXISTS("
                    + "SELECT 1 FROM discovery_runs WHERE run=coalesce("
                    + "(SELECT root FROM invocations WHERE child=runs.id),runs.id))) "
                    + "AND ($2 OR state!='queued' OR id NOT IN (SELECT root FROM "
                    + "operating_holds WHERE released IS NULL)) ORDER BY created LIMIT 1",
        r => (Run: ReadRun(r), Prompt: r.GetString(r.GetOrdinal("prompt"))),
        foreground,
        discovery,
        writer.Scalar("SELECT 1 FROM operating_holds WHERE released IS NULL LIMIT 1") == null
            || accounting.OpenForNewWork()
    ).SingleOrDefault();
        if (next.Run == null || !ReleaseExecution(next.Run))
            return null;
        Acquire(next.Run.RunId);
        if (
            next.Run.State == "queued"
            || next.Run.State == "resuming"
                && (
                    Catalog.DesignFor(next.Run.WorkflowVersion) != null
                    || writer.Scalar(
        "SELECT 1 FROM invocations WHERE parent=$0 AND consumed=0",
        next.Run.RunId
    ) != null))
        {
            Change(next.Run.RunId, "running");
            next.Run = next.Run with { State = "running" };
        }
        writer.Exec("INSERT INTO dispatching VALUES($0)", next.Run.RunId);
        return next;
    }
    );

    /// <summary>Waits until work is available for dispatch.</summary>
    public Task WaitForWork(
        CancellationToken token
    ) => wake.WaitAsync(
        TimeSpan.FromSeconds(1),
        token
    );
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
            writer.Exec("DELETE FROM dispatching WHERE run=$0", run);
            ReleaseIfIdle(TraceParent(run).Root);
            return 0;
        }
        );
    }

    /// <summary>Lists runs marked as running when recovery begins.</summary>
    public List<Run> RunningRecoveries()
    {
        lock (writer.Sync)
            return writer.Rows(
                $"SELECT {Columns} FROM runs WHERE state='running'",
                ReadRun
            );
    }

    /// <summary>Lists runs in the suspended state.</summary>
    public List<Run> Suspended()
    {
        lock (writer.Sync)
            return writer.Rows(
                $"SELECT {Columns} FROM runs WHERE state='suspended'",
                ReadRun
            );
    }

    /// <summary>Records a state observed by the dispatcher.</summary>
    public void Observe(Run run, string state, string? result = null) => writer.Write(
        () =>
    {
        if ((string?)writer.Scalar(
            "SELECT state FROM runs WHERE id=$0",
            run.RunId
        ) != run.State)
            return 0;
        if (state == "completed")
            (state, result) = CompleteRun(run, result);
        Change(run.RunId, state, result == null ? null : Catalog.Secrets.Redact(result));
        if (state is "uncertain" or "failed" or "interrupted")
            CloseInteraction(run.RunId, "invalidated");
        // Manual reconciliation has no dispatcher to release the checkout.
        if (run.State is "uncertain" or "interrupted")
            ReleaseIfIdle(TraceParent(run.RunId).Root);
        return 0;
    }
    );

    /// <summary>Marks a run for resumption after a native operation.</summary>
    public void ResumeOperation(string run) => writer.Write(
        () =>
    {
        if (writer.Scalar(
            "SELECT state FROM runs WHERE id=$0",
            run
        ) is string state && state is "suspended" or "running")
            Change(
            run,
            "resuming"
        );
        return 0;
    }
    );

    private void CloseInteraction(string run, string state)
    {
        if (writer.Exec(
            "UPDATE block_questions SET state=$1 WHERE run=$0 AND state IN ('staged','pending')",
            run,
            state
        ) > 0)
            writer.DescendantProjectionChanged(run);
    }

    private void Change(string id, string state, string? result = null)
    {
        writer.Exec(
            "UPDATE runs SET state=$1,result=$2,updated=$3 WHERE id=$0",
            id,
            state,
            result,
            Now()
        );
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
        if (writer.Scalar(
                "SELECT parent FROM invocations WHERE child=$0 AND child<>root",
                id
            ) is string parent)
        {
            string? parentState =
                writer.Scalar("SELECT state FROM runs WHERE id=$0", parent) as string;
            if (state is ("uncertain" or "interrupted") && parentState is ("failed" or "cancelled"))
                Change(parent, "uncertain");
            else if (parentState == "suspended")
                Change(parent, "resuming");
        }
    }

    private static Run ReadRun(SqliteDataReader r)
    {
        var run = new Run(
            r.GetString(0),
            r.GetString(1),
            r.GetString(2),
            r.GetString(3),
            r.GetString(4),
            r.IsDBNull(5) ? null : r.GetString(5),
            r.IsDBNull(6) ? null : r.GetString(6)
        )
        {
            Outcome = r.IsDBNull(8) ? null : r.GetString(8),
        };
        return run.Result != null && !r.IsDBNull(7)
            ? run with { TypedResult = JsonSerializer.Deserialize<JsonElement>(run.Result) } : run;
    }

    private static string Now() => DateTimeOffset.UtcNow.ToString("O");

    private void CheckAdmission(string owner, Submission input)
    {
        if (Convert.ToInt64(
            writer.Scalar(
            "SELECT count(*) FROM runs WHERE " + Unfinished
        )
        ) >= 256)
            throw new ApiError(429, "capacity");
        if (Convert.ToInt64(writer.Scalar("SELECT count(*) FROM runs")) >= 10000)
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
        string? revision = writer.Scalar(
            "SELECT revision FROM session_environments WHERE session=$0",
            session
        ) as string;
        if (environment is ":host" or ":sandbox"
            && RequireProfile(environment[1..]).Revision == revision)
            return;
        if (!Catalog.Discover(owner).Any(
            r => r.Type == "environment" && r.Id == environment && r.Revision == revision
        ))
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
            writer.Scalar("SELECT 1 FROM child_sessions WHERE session=$0", input.SessionId)
            != null
        )
            throw new ApiError(409, "delegated_session_requires_parent");
        if (input.BrainEvent == null && writer.Scalar(
            "SELECT 1 FROM brain_sessions WHERE session=$0",
            input.SessionId
        ) != null)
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
                        Capacity.Current
                );
            }
            catch (Exception e) when (e is InvalidDataException or JsonException)
            {
                throw new ApiError(422, "Response does not match its declared schema.");
            }
        }
        if (interaction.Options.Length != 0 && !interaction.Options.Contains(response))
            throw new ApiError(
            422,
            "invalid_choice"
        );
    }

    private (string State, string? Result) CompleteRun(Run run, string? result)
    {
        if (!ValidOutput(run.RunId, result))
        {
            writer.Exec(
                "INSERT OR REPLACE INTO reasons VALUES($0,'call_output_invalid')",
                run.RunId
            );
            return ("failed", null);
        }
        if (RemainingAge(run) <= TimeSpan.Zero)
        {
            string state = Ambiguous(run.RunId) ? "uncertain" : "failed";
            writer.Exec("INSERT OR IGNORE INTO reasons VALUES($0,'workflow_timeout')", run.RunId);
            return (state, null);
        }
        if (writer.Scalar("SELECT session FROM runs WHERE id=$0", run.RunId) is string)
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
        foreach ((string Id, string State) child in writer.Rows(
            "SELECT child,state FROM invocations JOIN runs ON child=id WHERE parent=$0 "
                + "AND child<>root AND "
                + "state IN ('running','queued','resuming','suspended')",
            r => (Id: r.GetString(0), State: r.GetString(1)),
            id
        ))
        {
            CloseInteraction(child.Id, "cancelled");
            Change(child.Id, child.State == "queued" ? "cancelled" : "cancelling");
            writer.AfterCommit(() => Active.Signal(child.Id));
        }
    }
}
