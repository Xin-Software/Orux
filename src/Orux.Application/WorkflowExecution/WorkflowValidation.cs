using System.Text.Json;

namespace Orux.Application.WorkflowExecution;

internal sealed class WorkflowValidation(
    IInvocationReader invocationData,
    IWorkflowStateReader workflowData,
    Catalog Catalog,
    ExecutionLimits Limits,
    ResourceAccessReader resources,
    WorkflowPolicyReader workflowReader,
    ProcedureAuthorityReader authorityReader)
{
    internal bool ValidOutput(string run, string? result)
    {
        if (invocationData.GetBindingByChild(run) is not string key)
            return true;
        try
        {
            if (result == null || !Catalog.TryCallable(key, out CallableWorkflow? target))
                return false;
            target.ValidateResult(
                workflowData.ReplyOutcome(run),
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
                invocationData.CountDescendants(root)) >= Catalog.CallLimits.Total
            || Convert.ToInt32(
                invocationData.CountActiveDescendants(root))
                    >= Catalog.CallLimits.Outstanding
        )
            throw new InvalidOperationException("invocation_limit");
        if (
            invocationData.HasStoppedAncestor(parent)
        )
            throw new InvalidOperationException("ancestor_unavailable");
        if (tools && workflowReader.TreeToolAdmissions(parent) >= Limits.Tools)
            throw new InvalidOperationException("tool_limit");
    }

    internal CallableWorkflow ValidateCall(string parent, WorkflowCall call)
    {
        if (
            string.IsNullOrEmpty(call.Key)
            || call.Key.Length > 256
            || !Catalog.TryCallable(call.Binding, out CallableWorkflow? target)
            || !authorityReader.CallableAvailable(parent, target)
        )
            throw new InvalidOperationException("callable_unavailable");
        _ = resources.Read(new(parent, "workflow", target.Name));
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
            invocationData.ReadExistingCallChild(parent, visit, call.Key)
            is string prior
        )
        {
            if (
                !invocationData.HasInvocation(
                    prior,
                    target.Binding,
                    call.Input,
                    target.Revision,
                    bookmark)
                || workflowData.ReadExistingCallBlockValues(prior)
                    != call.Delegation?.GetRawText()
            )
                throw new InvalidDataException("invocation_conflict");
            return true;
        }
        return false;
    }
}
