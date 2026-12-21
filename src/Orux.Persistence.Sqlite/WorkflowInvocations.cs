using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore : IWorkflowInvocations
{
    private const string Terminal = "'completed','failed','cancelled','interrupted','uncertain'";

    private void InitializeInvocations() =>
        writer.Exec(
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
            """
        );

    /// <summary>Returns the invocation origin and root for a run.</summary>
    public InvocationOrigin TraceParent(string run)
    {
        lock (writer.Sync)
            return writer
                    .Rows(
                        "SELECT root,parent,visit,depth,trace_span FROM invocations WHERE child=$0",
                        r => new InvocationOrigin(
                            r.GetString(0),
                            r.GetString(1),
                            r.GetString(2),
                            r.GetInt32(3),
                            r.IsDBNull(4) ? null : r.GetString(4)
                        ),
                        run
                    )
                    .SingleOrDefault()
                ?? new(run);
    }

    private bool InvocationPolicyCurrent(string run)
    {
        if (!RunGrantCurrent(run))
            return false;
        List<(string Binding, string Revision, string Owner, string Parent)> bindings =
            writer.Rows(
            "SELECT binding,contract,owner,parent FROM run_lineage JOIN invocations ON " +
            "invocations.child=ancestor JOIN runs ON runs.id=ancestor WHERE " +
            "run_lineage.child=$0",
            r => (
                Binding: r.GetString(0),
                Revision: r.GetString(1),
                Owner: r.GetString(2),
                Parent: r.GetString(3)
            ),
            run
        );
        return bindings.All(
            b =>
            Catalog.TryCallable(b.Binding, out CallableWorkflow? target)
            && CallableAvailable(b.Parent, target)
            && b.Revision == target.Revision
            && Catalog.Permits(b.Owner, "workflow/" + target.Name)
        );
    }

    /// <summary>Checks whether the parent run has any child invocations.</summary>
    public bool HasCalls(string parent)
    {
        lock (writer.Sync)
            return writer.Scalar("SELECT 1 FROM invocations WHERE parent=$0", parent) != null;
    }

    /// <summary>Checks whether the run was created by a child invocation.</summary>
    public bool IsChild(string run)
    {
        lock (writer.Sync)
            return writer.Scalar("SELECT 1 FROM invocations WHERE child=$0", run) != null;
    }

    /// <summary>Records and admits a batch of child workflow calls.</summary>
    public IReadOnlyList<Invocation> BeginCalls(
        string parent,
        string visit,
        string bookmark,
        IReadOnlyList<WorkflowCall> calls,
        bool tools = false
    )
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
        TaskPermit? permit
    ) =>
        writer.Write(
            () =>
        {
            if (
                calls.Count < 1
                || calls.Count > Catalog.CallLimits.Batch
                || calls.Select(c => c.Key).Distinct().Count() != calls.Count
            )
                throw new InvalidDataException("invalid_call_batch");
            if (!OperationAdmitted(
                parent
            ))
                throw new InvalidOperationException(
                "caller_unavailable"
            );
            string owner =
                writer.Scalar("SELECT owner FROM runs WHERE id=$0", parent)
                    as string
                ?? throw new InvalidOperationException("caller_unavailable");
            string root =
                writer.Scalar("SELECT root FROM invocations WHERE child=$0", parent) as string
                ?? parent;
            int depth =
                Convert.ToInt32(
                    writer.Scalar("SELECT depth FROM invocations WHERE child=$0", parent)
                ) + 1;
            foreach (WorkflowCall call in calls)
            {
                CallableWorkflow target = ValidateCall(parent, call);
                if (ExistingCall(parent, visit, bookmark, call, target))
                    continue;
                CheckCallLimits(parent, writer.BudgetRoot(parent), depth, tools);
                Run child = InsertRun(
                    owner,
                    new(
                        target.Workflow,
                        target.Version,
                        call.Input,
                        Guid.NewGuid().ToString("N"),
                        null,
                        target.Revision
                    )
                );
                InheritProviderSnapshot(parent, child.RunId);
                writer.Exec(
                    "INSERT INTO invocations(child,parent,root,depth,visit,call_key,binding," +
                    "contract,bookmark,tool,trace_span,model_attempt) VALUES($0,$1,$2,$3,$4,$5," +
                    "$6,$7,$8,$9,$10,CASE WHEN $9 THEN (SELECT id FROM attempts WHERE run=$1 " +
                    "AND visit=$4 ORDER BY rowid DESC LIMIT 1) END)",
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
                    System.Diagnostics.Activity.Current?.SpanId.ToString()
                );
                (string Run, string Block, string Visit)? block = Catalog.CurrentBlock.Value;
                writer.Exec(
                    "INSERT INTO grant_runs SELECT $0,grant_id FROM grant_runs WHERE run=$1",
                    child.RunId,
                    parent
                );
                IEnumerable<string[]> inherited = new[]
                {
                    Scope(parent, ""),
                    block?.Run == parent ? Scope(parent, block.Value.Block) : null,
                    Catalog.Access.For(owner)?.ToArray(),
                }.OfType<string[]>();
                SaveScope(
                    child.RunId,
                    "",
                    inherited.Aggregate(target.Grants.AsEnumerable(), (a, b) => a.Intersect(b))
                );
                AssignChildContext(owner, parent, child, root, call, tools, block, permit);
                WriteResolution(
                    parent,
                    new("workflow", target.Name, 1, target.Revision, target.Description)
                );
                writer.Changed(parent);
                writer.Changed(child.RunId);
            }
            return ReadInvocations(
                "parent=$0 AND visit=$1 AND bookmark=$2",
                parent,
                visit,
                bookmark
            );
        }
        );

    private long TreeActivityCharges(string run) => Convert.ToInt64(
        writer.Scalar(
        """
        SELECT COALESCE(sum(activations),0) FROM activity_charges WHERE run IN
        (SELECT child FROM run_lineage WHERE ancestor=$0)
        """,
        writer.BudgetRoot(run)
    )
    );

    // Receipts are charged at admission, including failed/cancelled operations. Deterministic
    // child calls do not consume the model-tool budget. All callers hold writer's transaction.
    private long TreeToolAdmissions(string run) => Convert.ToInt64(
        writer.Scalar(
        """
        WITH tree AS (SELECT child FROM run_lineage WHERE ancestor=$0)
        SELECT (SELECT count(*) FROM local_calls WHERE run IN tree) +
               (SELECT count(*) FROM invocations WHERE tool=1 AND parent IN tree)
        """,
        writer.BudgetRoot(run)
    )
    );

    private const string InvocationQuery = """
        SELECT parent,root,child,visit,call_key,binding,state,result,
            EXISTS(SELECT 1 FROM reasons WHERE run=child AND reason='call_output_invalid'),
            (SELECT value FROM block_values WHERE run=child AND name='reply.outcome'),
            (SELECT value FROM block_values WHERE run=child AND name='reply.operation') FROM
            invocations JOIN runs ON id=child
        """;

    private List<Invocation> ReadInvocations(
        string where,
        params object?[] args
    ) => ReadInvocationsPage(
        where,
        null,
        args
    );
    private List<Invocation> ReadInvocationsPage(string where, int? limit, params object?[] args)
    {
        lock (writer.Sync)
            return writer.Rows(
                InvocationQuery + " WHERE " + where + " ORDER BY invocations.rowid" +
                    (limit.HasValue ? " LIMIT " + limit.Value : ""),
                r => new Invocation(
                    r.GetString(0),
                    r.GetString(1),
                    r.GetString(2),
                    r.GetString(3),
                    r.GetString(4),
                    r.GetString(5),
                    r.GetString(6),
                    r.IsDBNull(7) ? null : r.GetString(7)
                )
                {
                    InvalidOutput = r.GetBoolean(8),
                    Outcome = r.IsDBNull(9) ? null : r.GetString(9),
                    Operational = r.IsDBNull(10)
                        ? (OperationalValue<JsonElement>?)null
                        : JsonSerializer.Deserialize<OperationalValue<JsonElement>>(
                            r.GetString(10),
                            WorkflowDesign.Json
                ),
                },
                args
            );
    }

    /// <summary>Pages through the child invocations of a run.</summary>
    public RecordPage<Invocation> ChildInvocations(
        string owner,
        string parent,
        string? after = null,
        int limit = 50
    )
    {
        lock (writer.Sync)
        {
            Get(owner, parent);
            if (limit is < 1 or > 100 || after?.Length > 128)
                throw new ApiError(
                422,
                "invalid_record_page"
            );
            long cursor = after == null ? 0 : Convert.ToInt64(
                writer.Scalar(
                "SELECT rowid FROM invocations WHERE parent=$0 AND child=$1",
                parent,
                after
            )
                ?? throw new ApiError(422, "invalid_record_cursor")
            );
            List<long> sizes = writer.Rows(
                """
                SELECT coalesce(octet_length(result),0) FROM invocations JOIN runs ON id=child
                WHERE parent=$0 AND invocations.rowid>$1 ORDER BY invocations.rowid LIMIT $2
                """,
                r => r.GetInt64(0),
                parent,
                cursor,
                limit + 1
            );
            int count = ResultPageSize(sizes, limit);
            List<Invocation> rows = ReadInvocationsPage(
                "parent=$0 AND invocations.rowid>$1",
                count,
                parent,
                cursor
            );
            return new(rows, sizes.Count > count ? rows[^1].Child : null);
        }
    }

    /// <summary>Checks whether the parent visit has an armed call to consume.</summary>
    public bool Waiting(string parent, string visit)
    {
        lock (writer.Sync)
            return writer.Scalar(
                    "SELECT 1 FROM invocations WHERE parent=$0 AND visit=$1 AND consumed=0",
                    parent,
                    visit
                ) != null;
    }

    /// <summary>Checks for a child call matching the parent visit and bookmark.</summary>
    public bool MatchesBookmark(string parent, string visit, string bookmark)
    {
        lock (writer.Sync)
            return !Waiting(parent, visit)
                ? writer.Scalar(
                    "SELECT 1 FROM invocations WHERE parent=$0 AND visit=$1 AND bookmark=$2",
                    parent,
                    visit,
                    bookmark
                ) == null
                : writer.Scalar(
                    "SELECT 1 FROM invocations WHERE parent=$0 AND visit=$1 AND bookmark=$2 " +
                    "AND consumed=0",
                    parent,
                    visit,
                    bookmark
                ) != null;
    }

    /// <summary>Checks whether a waiting parent has settled child calls.</summary>
    public bool Ready(string parent, string visit)
    {
        lock (writer.Sync)
            return Waiting(parent, visit)
                && writer.Scalar(
                    "SELECT 1 FROM invocations JOIN runs ON id=child WHERE parent=$0 AND " +
                    $"visit=$1 AND child<>root AND consumed=0 AND state NOT IN ({Terminal})",
                    parent,
                    visit
                ) == null;
    }

    /// <summary>Consumes the settled child results for the parent visit.</summary>
    public IReadOnlyList<Invocation> Consume(string parent, string visit) =>
        writer.Write(
            () =>
        {
            if (!Ready(parent, visit))
                throw new InvalidOperationException("call_not_ready");
            List<Invocation> receipts = ReadInvocations(
                "parent=$0 AND visit=$1 AND consumed=0",
                parent,
                visit
            );
            foreach (Invocation receipt in receipts)
            {
                if (receipt.State is ("completed" or "failed") && !InvocationPolicyCurrent(
                    receipt.Child
                ))
                    throw new InvalidOperationException("call_authority_changed");
                writer.Changed(parent);
            }
            writer.Exec(
                "UPDATE invocations SET consumed=1 WHERE parent=$0 AND visit=$1 AND consumed=0",
                parent,
                visit
            );
            List<Invocation> settled = ReconcileCalls(
                parent,
                visit,
                receipts.Where(r => r.Child != r.Root).ToList()
            );
            return receipts.Select(
                r => r.Child == r.Root ? AdmissionReceipt(r)
                    : settled.Single(s => s.Child == r.Child)
            ).ToList();
        }
        );

    private static object AcceptedTask(
        string runId,
        string parent,
        string sessionId,
        string? parentSessionId,
        string version
    ) => new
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
        string output = writer.Rows(
            """
            SELECT c.session,p.session,c.version FROM runs c JOIN runs p ON p.id=$1 WHERE c.id=$0
            """,
            r => JsonSerializer.Serialize(
                AcceptedTask(
                    receipt.Child,
                    receipt.Parent,
                    r.GetString(0),
                    Text(r, 1),
                    r.GetString(2)
                )
            ),
            receipt.Child,
            receipt.Parent
        ).Single();
        return receipt with
        {
            State = "completed",
            Output = output,
            Outcome = null,
            Operational = null,
            InvalidOutput = false,
        };
    }

    private void ArmCalls(string run, IEnumerable<string> visits)
    {
        foreach (string visit in visits)
            writer.Exec(
                "UPDATE invocations SET armed=1 WHERE parent=$0 AND visit=$1 AND consumed=0",
                run,
                visit
            );
    }

    /// <summary>Checks the parent run tree for unsettled child calls.</summary>
    public bool HasUnsettledChildren(string parent)
    {
        lock (writer.Sync)
            return writer.Scalar(
                "SELECT 1 FROM run_tree JOIN runs ON id=child WHERE ancestor=$0 AND child!=$0 " +
                $"AND (state NOT IN ({Terminal}) OR state IN ('uncertain','interrupted'))",
                parent
            ) != null;
    }

    /// <summary>Checks the parent visit and its descendants for unsettled child calls.</summary>
    public bool HasUnsettledChildren(string parent, string visit)
    {
        lock (writer.Sync)
            return writer.Scalar(
                "SELECT 1 FROM invocations origin JOIN run_tree tree ON " +
                "tree.ancestor=origin.child JOIN runs ON runs.id=tree.child WHERE " +
                $"origin.root<>origin.child AND origin.parent=$0 AND origin.visit=$1 " +
                $"AND (runs.state NOT IN ({Terminal}) OR " +
                "runs.state IN ('uncertain','interrupted'))",
                parent,
                visit
            ) != null;
    }

    private bool ValidOutput(string run, string? result)
    {
        if (writer.Scalar("SELECT binding FROM invocations WHERE child=$0", run) is not string key)
            return true;
        try
        {
            if (result == null || !Catalog.TryCallable(key, out CallableWorkflow? target))
                return false;
            target.ValidateResult(
                writer.Scalar(
                "SELECT value FROM block_values WHERE run=$0 AND name='reply.outcome'",
                run
            ) as string,
                result
            );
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
                writer.Scalar(
                    "SELECT count(*) FROM invocations WHERE parent IN " +
                    "(SELECT child FROM run_lineage WHERE ancestor=$0)",
                    root
                )
            ) >= Catalog.CallLimits.Total
            || Convert.ToInt32(
                writer.Scalar(
                    "SELECT count(*) FROM invocations JOIN runs ON child=id WHERE " +
                    $"parent IN (SELECT child FROM run_lineage WHERE ancestor=$0) " +
                    $"AND state NOT IN ({Terminal})",
                    root
                )
            ) >= Catalog.CallLimits.Outstanding
            || RunCapacityReached()
        )
            throw new InvalidOperationException("invocation_limit");
        if (
            writer.Scalar(
                "SELECT 1 FROM run_tree JOIN runs ON id=ancestor WHERE child=$0 AND " +
                $"state IN ({Terminal},'cancelling')",
                parent
            ) != null
        )
            throw new InvalidOperationException("ancestor_unavailable");
        if (tools && TreeToolAdmissions(parent) >= Limits.Tools)
            throw new InvalidOperationException("tool_limit");
    }

    private bool RunCapacityReached() =>
        Convert.ToInt32(
            writer.Scalar($"SELECT count(*) FROM runs WHERE state NOT IN ({Terminal})")
        ) >= 256 || Convert.ToInt32(writer.Scalar("SELECT count(*) FROM runs")) >= 10000;

    private CallableWorkflow ValidateCall(string parent, WorkflowCall call)
    {
        if (
            string.IsNullOrEmpty(call.Key)
            || call.Key.Length > 256
            || !Catalog.TryCallable(call.Binding, out CallableWorkflow? target)
            || !CallableAvailable(parent, target)
        )
            throw new InvalidOperationException("callable_unavailable");
        DemandResource(parent, "workflow", target.Name);
        target.Input.Validate(call.Input, Capacity.Current);
        Catalog.Secrets.Reject(call.Input);
        return target;
    }

    private bool ExistingCall(
        string parent,
        string visit,
        string bookmark,
        WorkflowCall call,
        CallableWorkflow target
    )
    {
        if (
            writer.Scalar(
                "SELECT child FROM invocations WHERE parent=$0 AND visit=$1 AND " +
                "call_key=$2",
                parent,
                visit,
                call.Key
            )
            is string prior
        )
        {
            if (
                writer.Scalar(
                    "SELECT 1 FROM invocations JOIN runs ON runs.id=child WHERE " +
                    "child=$0 AND binding=$1 AND prompt=$2 AND contract=$3 AND " +
                    "bookmark=$4",
                    prior,
                    target.Binding,
                    call.Input,
                    target.Revision,
                    bookmark
                ) == null
                || writer.Scalar(
                    "SELECT value FROM block_values WHERE run=$0 AND name='call.delegation'",
                    prior
                ) as string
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
        TaskPermit? permit
    )
    {
        if (permit != null)
        {
            StartTask(parent, child.RunId, permit);
            QueueObjective(child);
            BindForecast(parent, call.Key, child.RunId, permit.CommandCall);
            return;
        }
        WorkflowRow? row =
            block?.Run == parent
                ? Catalog
                    .DesignFor(BlockVersion(parent))
                    ?.Rows.Single(r => r.Id == block.Value.Block)
                : null;
        ChildSession? selection = row?.ChildSessions?.GetValueOrDefault(call.Binding);
        bool independent = row?.Kind == "Delegate workflow" || selection?.Delegate == true;
        if (independent)
        {
            BindForecast(parent, null, child.RunId);
            SubscribeInitiator(parent, child.RunId);
            root = child.RunId;
            writer.Exec("UPDATE invocations SET root=child,armed=1 WHERE child=$0", root);
            QueueObjective(child);
            writer.AfterCommit(Wake);
        }
        SaveSelection(child.RunId, call, tools && selection != null);
        if (selection != null)
            DelegateSession(
                owner,
                parent,
                child.RunId,
                root,
                selection.Resolve(call.Delegation)
            );
        else if (independent)
        {
            string session = NewSession(owner, "", null, null, null).SessionId;
            writer.Exec("UPDATE runs SET session=$1 WHERE id=$0", root, session);
            checkouts.Request(root, session);
        }
        else if (writer.Scalar("SELECT 1 FROM contexts WHERE id=$0", parent) != null)
        {
            Derive(child.RunId, ContextId(parent));
            Declare(child.RunId);
        }
    }

    private void SaveSelection(string child, WorkflowCall call, bool expected)
    {
        if (call.Delegation is { } metadata)
        {
            if (!expected)
                throw new InvalidDataException("unexpected_delegation");
            Catalog.Secrets.Reject(metadata.GetRawText());
            writer.Exec(
                "INSERT INTO block_values VALUES($0,'call.delegation',$1)",
                child,
                metadata.GetRawText()
            );
        }
    }

    private string[] SettleChildSessions(List<Invocation> receipts)
    {
        var nested = new List<string>();
        foreach (Invocation receipt in receipts)
        {
            if (
                writer.Scalar("SELECT session FROM runs WHERE id=$0", receipt.Child)
                is string session
            )
            {
                if (receipt.State == "completed")
                    PublishContext(receipt.Child);
                if (
                    receipt.State is not ("uncertain" or "interrupted")
                    && !Ambiguous(receipt.Child)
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
        List<Invocation> receipts
    )
    {
        string[] successful = SettleChildSessions(receipts);
        if (
            successful.Length != 0
            && writer.Scalar("SELECT 1 FROM contexts WHERE id=$0", parent) != null
            && MergeContexts(successful, ContextId(parent)) is { } conflict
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
                                new(parent, visit)
                            ),
                        }
                        : r
                )
                .ToList();
        return receipts;
    }
}
