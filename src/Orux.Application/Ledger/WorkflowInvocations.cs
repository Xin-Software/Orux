using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class WorkflowCalls
{

    /// <summary>Returns the invocation origin and root for a run.</summary>
    public InvocationOrigin TraceParent(string run) =>
        writer.Queries.Get<TraceParentQuery, InvocationOrigin>(
            new TraceParentQuery(run)).Value;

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
    public bool HasCalls(string parent) =>
        writer.Queries.Get<HasCallsQuery, bool>(
            new HasCallsQuery(parent)).Value;

    /// <summary>Checks whether the run was created by a child invocation.</summary>
    public bool IsChild(string run) =>
        writer.Queries.Get<IsChildQuery, bool>(
            new IsChildQuery(run)).Value;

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
            return writer.Commands.Send<AdmitCallsCommand, List<Invocation>>(
                new AdmitCallsCommand(parent, visit, bookmark, calls, tools, null)).Value;
        }
        catch (InvalidOperationException ex) when (ex.Message is "tool_limit" or "invocation_limit")
        {
            // The failed admission transaction has rolled back all proposed child effects.
            accounting.SetReason(parent, ex.Message);
            throw;
        }
    }

    internal long TreeActivityCharges(string run) => Convert.ToInt64(
        writer.Execution.Runs.ReadTreeActivityCharges(writer.BudgetRoot(run)));

    // Receipts are charged at admission, including failed/cancelled operations. Deterministic
    // child calls do not consume the model-tool budget. All callers hold writer's transaction.
    internal long TreeToolAdmissions(string run) => Convert.ToInt64(
        writer.Execution.Invocations.ReadTreeToolAdmissions(writer.BudgetRoot(run)));

    /// <summary>Pages through the child invocations of a run.</summary>
    public RecordPage<Invocation> ChildInvocations(
        string owner,
        string parent,
        string? after = null,
        int limit = 50) =>
        writer.Queries.Get<ChildInvocationsQuery, RecordPage<Invocation>>(
            new ChildInvocationsQuery(owner, parent, after, limit)).Value;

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

    internal Invocation AdmissionReceipt(Invocation receipt)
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
    public bool HasUnsettledChildren(string parent) =>
        writer.Queries.Get<HasUnsettledChildrenQuery, bool>(
            new HasUnsettledChildrenQuery(parent)).Value;

    /// <summary>Checks the parent visit and its descendants for unsettled child calls.</summary>
    public bool HasUnsettledChildren(string parent, string visit) =>
        writer.Queries.Get<HasUnsettledVisitChildrenQuery, bool>(
            new HasUnsettledVisitChildrenQuery(parent, visit)).Value;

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

    internal void CheckCallLimits(string parent, string root, int depth, bool tools)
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

    internal CallableWorkflow ValidateCall(string parent, WorkflowCall call)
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

    internal bool ExistingCall(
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

    internal void AssignChildContext(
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

    internal List<Invocation> ReconcileCalls(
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
