using System.Text.Json;
using Orux.Core;

namespace Orux.Application.WorkflowExecution;

internal sealed partial class WorkflowCalls
{
    /// <summary>Returns the invocation origin and root for a run.</summary>
    public InvocationOrigin TraceParent(string run) =>
        queries.Get<TraceParentQuery, InvocationOrigin>(
            new(run)).Require();

    /// <inheritdoc />
    public bool InvocationPolicyCurrent(string run) =>
        workflowReader.InvocationPolicyCurrent(run);

    /// <summary>Checks whether the parent run has any child invocations.</summary>
    public bool HasCalls(string parent) =>
        queries.Get<HasCallsQuery, bool>(
            new HasCallsQuery(parent)).Require();

    /// <summary>Checks whether the run was created by a child invocation.</summary>
    public bool IsChild(string run) =>
        queries.Get<IsChildQuery, bool>(
            new IsChildQuery(run)).Require();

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
            return commands.Send<AdmitCallsCommand, List<Invocation>>(
                new AdmitCallsCommand(parent, visit, bookmark, calls, tools, null)).Require();
        }
        catch (InvalidOperationException ex) when (ex.Message is "tool_limit" or "invocation_limit")
        {
            // The failed admission transaction has rolled back all proposed child effects.
            accounting.SetReason(parent, ex.Message);
            throw;
        }
    }

    // Receipts are charged at admission, including failed/cancelled operations. Deterministic
    // child calls do not consume the model-tool budget. All callers hold writer's transaction.
    /// <inheritdoc />
    public long TreeToolAdmissions(string run) =>
        workflowReader.TreeToolAdmissions(run);

    /// <summary>Pages through the child invocations of a run.</summary>
    public RecordPage<Invocation> ChildInvocations(
        string owner,
        string parent,
        string? after = null,
        int limit = 50) =>
        queries.Get<ChildInvocationsQuery, RecordPage<Invocation>>(
            new(owner, parent, after, limit)).Require();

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
            executionData.AdmissionReceipt(receipt.Child, receipt.Parent)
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
            executionData.ArmCalls(run, visit);
    }

    /// <summary>Checks the parent run tree for unsettled child calls.</summary>
    public bool HasUnsettledChildren(string parent) =>
        queries.Get<HasUnsettledChildrenQuery, bool>(
            new HasUnsettledChildrenQuery(parent)).Require();

    /// <summary>Checks the parent visit and its descendants for unsettled child calls.</summary>
    public bool HasUnsettledChildren(string parent, string visit) =>
        queries.Get<HasUnsettledVisitChildrenQuery, bool>(
            new HasUnsettledVisitChildrenQuery(parent, visit)).Require();
}
