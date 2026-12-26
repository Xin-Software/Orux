using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.ExecutionQueries;

namespace Orux.Persistence.Sqlite;

internal sealed partial class WorkflowCalls
{
    internal void InitializeInvocations() =>
        writer.Execute(
            """
            CREATE TABLE IF NOT EXISTS invocations(
                child TEXT PRIMARY KEY REFERENCES runs(id), parent TEXT NOT NULL REFERENCES
                runs(id),
                root TEXT NOT NULL REFERENCES runs(id),depth INTEGER NOT NULL,visit TEXT NOT NULL,
                trace_span TEXT,tool INTEGER NOT NULL,bookmark TEXT NOT NULL,call_key TEXT NOT NULL,
                binding TEXT NOT NULL,contract TEXT NOT NULL,armed INTEGER NOT NULL DEFAULT 0,
                consumed INTEGER NOT NULL DEFAULT 0,model_attempt TEXT REFERENCES attempts(id),
                UNIQUE(parent,visit,call_key));
            CREATE INDEX IF NOT EXISTS invocation_root ON invocations(root);
            -- Delegation starts a lifetime tree but retains the original spending limits.
            CREATE TEMP VIEW run_lineage AS WITH RECURSIVE tree(ancestor,child) AS (
                SELECT id,id FROM runs UNION ALL SELECT ancestor,i.child FROM tree JOIN invocations
                i ON i.parent=tree.child
            ) SELECT ancestor,child FROM tree;
            CREATE TEMP VIEW run_tree AS WITH RECURSIVE tree(ancestor,child) AS (
                SELECT id,id FROM runs UNION ALL SELECT ancestor,i.child FROM tree JOIN invocations
                i ON i.parent=tree.child AND i.root<>i.child
            ) SELECT ancestor,child FROM tree;
            """);

    /// <summary>Returns the invocation origin and root for a run.</summary>
    public InvocationOrigin TraceParent(string run)
    {
        lock (writer.Sync)
            return writer.Execution.Invocations.TraceParent(run).Select(r => new InvocationOrigin(
                r.Root,
                r.Parent,
                r.Visit,
                r.Depth,
                r.TraceSpan)).SingleOrDefault()
                ?? new(run);
    }

    internal bool InvocationPolicyCurrent(string run)
    {
        if (!Access.RunGrantCurrent(run))
            return false;
        List<(string Binding, string Revision, string Owner, string Parent)> bindings =
            writer.Execution.Invocations.InvocationPolicyCurrent(run).Select(r => (
                Binding: r.Binding,
                Revision: r.Contract,
                Owner: r.Owner,
                Parent: r.Parent)).ToList();
        return bindings.All(
            b =>
            Catalog.TryCallable(b.Binding, out CallableWorkflow? target)
            && Procedures.CallableAvailable(b.Parent, target)
            && b.Revision == target.Revision
            && Catalog.Permits(b.Owner, "workflow/" + target.Name));
    }

    /// <summary>Checks whether the parent run has any child invocations.</summary>
    public bool HasCalls(string parent)
    {
        lock (writer.Sync)
            return writer.Execution.Invocations.HasParent(parent) != null;
    }

    /// <summary>Checks whether the run was created by a child invocation.</summary>
    public bool IsChild(string run)
    {
        lock (writer.Sync)
            return writer.Execution.Invocations.HasChild(run) != null;
    }

    /// <summary>Records and admits a batch of child workflow calls.</summary>
    public IReadOnlyList<Invocation> BeginCalls(
        string parent,
        string visit,
        string bookmark,
        IReadOnlyList<WorkflowCall> calls,
        bool tools = false)
    {
        try
        {
            return AdmitCalls(parent, visit, bookmark, calls, tools, null);
        }
        catch (InvalidOperationException ex) when (ex.Message is "tool_limit" or "invocation_limit")
        {
            // The failed admission transaction has rolled back all proposed child effects.
            accounting.SetReason(parent, ex.Message);
            throw;
        }
    }

    private IReadOnlyList<Invocation> AdmitCalls(
        string parent,
        string visit,
        string bookmark,
        IReadOnlyList<WorkflowCall> calls,
        bool tools,
        TaskPermit? permit) =>
        writer.Write(
            () =>
        {
            if (
                calls.Count < 1
                || calls.Count > Catalog.CallLimits.Batch
                || calls.Select(c => c.Key).Distinct().Count() != calls.Count
            )
                throw new InvalidDataException("invalid_call_batch");
            if (!Tools.OperationAdmitted(
                parent))
                throw new InvalidOperationException(
                    "caller_unavailable");
            string owner =
                writer.Execution.Runs.GetOwnerById(parent)
                    as string
                ?? throw new InvalidOperationException("caller_unavailable");
            string root =
                writer.Execution.Invocations.GetRootByChild(parent) as string
                ?? parent;
            int depth =
                Convert.ToInt32(
                    writer.Execution.Invocations.GetDepthByChild(parent)) + 1;
            foreach (WorkflowCall call in calls)
            {
                CallableWorkflow target = ValidateCall(parent, call);
                if (ExistingCall(parent, visit, bookmark, call, target))
                    continue;
                CheckCallLimits(parent, writer.BudgetRoot(parent), depth, tools);
                Run child = runStore().InsertRun(
                    owner,
                    new(
                        target.Workflow,
                        target.Version,
                        call.Input,
                        Guid.NewGuid().ToString("N"),
                        null,
                        target.Revision));
                Tools.InheritProviderSnapshot(parent, child.RunId);
                writer.Execution.Invocations.InsertAdmitCalls(
                    child.RunId,
                    parent,
                    root,
                    depth,
                    visit,
                    call.Key,
                    target.Binding,
                    target.Revision,
                    bookmark,
                    tools,
                    System.Diagnostics.Activity.Current?.SpanId.ToString());
                (string Run, string Block, string Visit)? block = Catalog.CurrentBlock.Value;
                writer.Grant.GrantRuns.InsertAdmitCalls(child.RunId, parent);
                IEnumerable<string[]> inherited = new[]
                {
                    Tools.Scope(parent, ""),
                    block?.Run == parent ? Tools.Scope(parent, block.Value.Block) : null,
                    Catalog.Access.For(owner)?.ToArray(),
                }.OfType<string[]>();
                Tools.SaveScope(
                    child.RunId,
                    "",
                    inherited.Aggregate(target.Grants.AsEnumerable(), (a, b) => a.Intersect(b)));
                AssignChildContext(owner, parent, child, root, call, tools, block, permit);
                Tools.WriteResolution(
                    parent,
                    new("workflow", target.Name, 1, target.Revision, target.Description));
                writer.Changed(parent);
                writer.Changed(child.RunId);
            }
            return ReadInvocations(parent, visit, bookmark);
        });

    internal long TreeActivityCharges(string run) => Convert.ToInt64(
        writer.Execution.Runs.ReadTreeActivityCharges(writer.BudgetRoot(run)));

    // Receipts are charged at admission, including failed/cancelled operations. Deterministic
    // child calls do not consume the model-tool budget. All callers hold writer's transaction.
    internal long TreeToolAdmissions(string run) => Convert.ToInt64(
        writer.Execution.Invocations.ReadTreeToolAdmissions(writer.BudgetRoot(run)));

    private List<Invocation> ReadInvocations(
        string parent,
        string? visit = null,
        string? bookmark = null,
        long? after = null,
        int? limit = null)
    {
        lock (writer.Sync)
            return writer.Execution.Invocations
                .ReadInvocationsPage(parent, visit, bookmark, after, limit)
                .Select(r => new Invocation(
                    r.Parent,
                    r.Root,
                    r.Child,
                    r.Visit,
                    r.CallKey,
                    r.Binding,
                    r.State,
                    r.Result)
                {
                    InvalidOutput = r.InvalidOutput,
                    Outcome = r.Outcome,
                    Operational = r.Operation is null
                    ? (OperationalValue<JsonElement>?)null
                    : JsonSerializer.Deserialize<OperationalValue<JsonElement>>(
                        r.Operation!,
                        WorkflowDesign.Json),
                }).ToList();
    }

    /// <summary>Pages through the child invocations of a run.</summary>
    public RecordPage<Invocation> ChildInvocations(
        string owner,
        string parent,
        string? after = null,
        int limit = 50)
    {
        lock (writer.Sync)
        {
            Runs.Get(owner, parent);
            if (limit is < 1 or > 100 || after?.Length > 128)
                throw new ApiError(
                    422,
                    "invalid_record_page");
            long cursor = after == null ? 0 : Convert.ToInt64(
                writer.Execution.Invocations.ReadChildInvocations(parent, after)
                ?? throw new ApiError(422, "invalid_record_cursor"));
            List<long> sizes = writer.Execution.Invocations.ChildInvocations(
                                parent,
                                cursor,
                                limit + 1);
            int count = ResultPageSize(sizes, limit);
            List<Invocation> rows = ReadInvocations(parent, after: cursor, limit: count);
            return new(rows, sizes.Count > count ? rows[^1].Child : null);
        }
    }

    /// <summary>Checks whether the parent visit has an armed call to consume.</summary>
    public bool Waiting(string parent, string visit)
    {
        lock (writer.Sync)
            return writer.Execution.Invocations.ReadWaiting(parent, visit) != null;
    }

    /// <summary>Checks for a child call matching the parent visit and bookmark.</summary>
    public bool MatchesBookmark(string parent, string visit, string bookmark)
    {
        lock (writer.Sync)
            return !Waiting(parent, visit)
                ? writer.Execution.Invocations.ReadMatchesBookmarkParent(parent, visit, bookmark) ==
                    null
                : writer.Execution.Invocations.ReadMatchesBookmark(parent, visit, bookmark) != null;
    }

    /// <summary>Checks whether a waiting parent has settled child calls.</summary>
    public bool Ready(string parent, string visit)
    {
        lock (writer.Sync)
            return Waiting(parent, visit)
                && writer.Execution.Invocations.Ready(parent, visit) == null;
    }

    /// <summary>Consumes the settled child results for the parent visit.</summary>
    public IReadOnlyList<Invocation> Consume(string parent, string visit) =>
        writer.Write(
            () =>
        {
            if (!Ready(parent, visit))
                throw new InvalidOperationException("call_not_ready");
            List<Invocation> receipts = ReadInvocations(parent, visit);
            foreach (Invocation receipt in receipts)
            {
                if (receipt.State is ("completed" or "failed") && !InvocationPolicyCurrent(
                    receipt.Child))
                    throw new InvalidOperationException("call_authority_changed");
                writer.Changed(parent);
            }
            writer.Execution.Invocations.UpdateConsume(parent, visit);
            List<Invocation> settled = ReconcileCalls(
                parent,
                visit,
                receipts.Where(r => r.Child != r.Root).ToList());
            return receipts.Select(
                r => r.Child == r.Root ? AdmissionReceipt(r)
                    : settled.Single(s => s.Child == r.Child)).ToList();
        });

    internal static object AcceptedTask(
        string runId,
        string parent,
        string sessionId,
        string? parentSessionId,
        string version) => new
        {
            status = "accepted",
            runId,
            sessionId,
            parent,
            parentSessionId,
            version,
            correlationId = runId,
        };

    private Invocation AdmissionReceipt(Invocation receipt)
    {
        string output =
            writer.Execution.Runs.AdmissionReceipt(receipt.Child, receipt.Parent)
                .Select(r => JsonSerializer.Serialize(
                    AcceptedTask(
                        receipt.Child,
                        receipt.Parent,
                        r.Session,
                        r.ParentSession,
                        r.Version))).Single();
        return receipt with
        {
            State = "completed",
            Output = output,
            Outcome = null,
            Operational = null,
            InvalidOutput = false,
        };
    }

    internal void ArmCalls(string run, IEnumerable<string> visits)
    {
        foreach (string visit in visits)
            writer.Execution.Invocations.UpdateArmCalls(run, visit);
    }

    /// <summary>Checks the parent run tree for unsettled child calls.</summary>
    public bool HasUnsettledChildren(string parent)
    {
        lock (writer.Sync)
            return writer.Execution.Invocations.ReadHasUnsettledChildrenAncestor(parent) != null;
    }

    /// <summary>Checks the parent visit and its descendants for unsettled child calls.</summary>
    public bool HasUnsettledChildren(string parent, string visit)
    {
        lock (writer.Sync)
            return writer.Execution.Invocations.ReadHasUnsettledChildren(parent, visit) != null;
    }

    internal bool ValidOutput(string run, string? result)
    {
        if (writer.Execution.Invocations.GetBindingByChild(run) is not string key)
            return true;
        try
        {
            if (result == null || !Catalog.TryCallable(key, out CallableWorkflow? target))
                return false;
            target.ValidateResult(
                writer.Execution.BlockValues.ReadSetReplyCore(run) as string,
                result);
            return true;
        }
        catch (Exception e) when (e is InvalidDataException or JsonException)
        {
            return false;
        }
    }

    private void CheckCallLimits(string parent, string root, int depth, bool tools)
    {
        if (
            depth > Catalog.CallLimits.Depth
            || Convert.ToInt32(
                writer.Execution.Invocations.CountDescendants(root)) >= Catalog.CallLimits.Total
            || Convert.ToInt32(
                writer.Execution.Invocations.CountActiveDescendants(root))
                    >= Catalog.CallLimits.Outstanding
            || RunCapacityReached()
        )
            throw new InvalidOperationException("invocation_limit");
        if (
            writer.Execution.Invocations.ReadCheckCallLimits(parent) != null
        )
            throw new InvalidOperationException("ancestor_unavailable");
        if (tools && TreeToolAdmissions(parent) >= Limits.Tools)
            throw new InvalidOperationException("tool_limit");
    }

    private bool RunCapacityReached() =>
        Convert.ToInt32(
            writer.Execution.Runs.ReadRunCapacityReached()) >= 256
                || Convert.ToInt32(writer.Execution.Runs.Count()) >= 10000;

    private CallableWorkflow ValidateCall(string parent, WorkflowCall call)
    {
        if (
            string.IsNullOrEmpty(call.Key)
            || call.Key.Length > 256
            || !Catalog.TryCallable(call.Binding, out CallableWorkflow? target)
            || !Procedures.CallableAvailable(parent, target)
        )
            throw new InvalidOperationException("callable_unavailable");
        Tools.DemandResource(parent, "workflow", target.Name);
        target.Input.Validate(call.Input, Capacity.Current);
        Catalog.Secrets.Reject(call.Input);
        return target;
    }

    private bool ExistingCall(
        string parent,
        string visit,
        string bookmark,
        WorkflowCall call,
        CallableWorkflow target)
    {
        if (
            writer.Execution.Invocations.ReadExistingCallChild(parent, visit, call.Key)
            is string prior
        )
        {
            if (
                writer.Execution.Invocations.ReadExistingCall(
                    prior,
                    target.Binding,
                    call.Input,
                    target.Revision,
                    bookmark) == null
                || writer.Execution.BlockValues.ReadExistingCall(prior) as string
                    != call.Delegation?.GetRawText()
            )
                throw new InvalidDataException("invocation_conflict");
            return true;
        }
        return false;
    }

    private void AssignChildContext(
        string owner,
        string parent,
        Run child,
        string root,
        WorkflowCall call,
        bool tools,
        (string Run, string Block, string Visit)? block,
        TaskPermit? permit)
    {
        if (permit != null)
        {
            StartTask(parent, child.RunId, permit);
            Budget.QueueObjective(child);
            writer.Promise.BindForecast(parent, call.Key, child.RunId, permit.CommandCall);
            return;
        }
        WorkflowRow? row =
            block?.Run == parent
                ? Catalog
                    .DesignFor(Blocks.BlockVersion(parent))
                    ?.Rows.Single(r => r.Id == block.Value.Block)
                : null;
        ChildSession? selection = row?.ChildSessions?.GetValueOrDefault(call.Binding);
        bool independent = row?.Kind == "Delegate workflow" || selection?.Delegate == true;
        if (independent)
        {
            writer.Promise.BindForecast(parent, null, child.RunId);
            SubscribeInitiator(parent, child.RunId);
            root = child.RunId;
            writer.Execution.Invocations.UpdateAssignChildContext(root);
            Budget.QueueObjective(child);
            writer.AfterCommit(Runs.Wake);
        }
        SaveSelection(child.RunId, call, tools && selection != null);
        if (selection != null)
            Sessions.DelegateSession(
                owner,
                parent,
                child.RunId,
                root,
                selection.Resolve(call.Delegation));
        else if (independent)
        {
            string session = Sessions.NewSession(owner, "", null, null, null).SessionId;
            writer.Execution.Runs.UpdateAssignChildContext(root, session);
            checkouts.Request(root, session);
        }
        else if (writer.Context.Contexts.HasId(parent) != null)
        {
            Sessions.Derive(child.RunId, Sessions.ContextId(parent));
            Sessions.Declare(child.RunId);
        }
    }

    private void SaveSelection(string child, WorkflowCall call, bool expected)
    {
        if (call.Delegation is { } metadata)
        {
            if (!expected)
                throw new InvalidDataException("unexpected_delegation");
            Catalog.Secrets.Reject(metadata.GetRawText());
            writer.Execution.BlockValues.InsertSaveSelection(child, metadata.GetRawText());
        }
    }

    private string[] SettleChildSessions(List<Invocation> receipts)
    {
        var nested = new List<string>();
        foreach (Invocation receipt in receipts)
        {
            if (
                writer.Execution.Runs.GetSessionById(receipt.Child)
                is string session
            )
            {
                if (receipt.State == "completed")
                    Sessions.PublishContext(receipt.Child);
                if (
                    receipt.State is not ("uncertain" or "interrupted")
                    && !Runs.Ambiguous(receipt.Child)
                )
                {
                    checkouts.ReleaseChild(receipt.Root, session);
                }
            }
            else if (receipt.State == "completed")
                nested.Add(receipt.Child);
        }
        return nested.ToArray();
    }

    private List<Invocation> ReconcileCalls(
        string parent,
        string visit,
        List<Invocation> receipts)
    {
        string[] successful = SettleChildSessions(receipts);
        if (
            successful.Length != 0
            && writer.Context.Contexts.HasId(parent) != null
            && Sessions.MergeContexts(successful, Sessions.ContextId(parent)) is { } conflict
        )
            return receipts
                .Select(
                    r =>
                    successful.Contains(r.Child)
                        ? r with
                        {
                            State = "failed",
                            Output = null,
                            Outcome = null,
                            Operational = new OperationalFailure(
                                "session_conflict",
                                conflict,
                                new(parent, visit)),
                        }
                        : r)
                .ToList();
        return receipts;
    }
}
