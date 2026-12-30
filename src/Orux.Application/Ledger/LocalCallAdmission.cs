using Orux.Core;
using static Orux.Application.Ledger.RunDispatch;

namespace Orux.Application.Ledger;

internal sealed class LocalCallAdmission(
    IExecutionChanges executionChanges,
    IDispatchStore dispatchData,
    IExecutionStore executionData,
    Catalog Catalog,
    ExecutionLimits Limits,
    PromiseLedger PromiseLedger,
    IQueryBus queries,
    WorkflowPolicyReader workflowReader)
{
    internal bool OperationAdmitted(string run) => workflowReader.InvocationPolicyCurrent(run) &&
        OperationScope.CanAdmit(
            run,
            executionData.GetStateById(run));

    internal string AdmitLocalCall(string run, string? toolName)
    {
        if (!OperationAdmitted(run) ||
            workflowReader.TreeToolAdmissions(run) >= Limits.Tools)
            throw new InvalidOperationException("tool_limit");
        string call = Guid.NewGuid().ToString("N");
        (string Run, string Block, string Visit)? occurrence = Catalog.CurrentBlock.Value;
        dispatchData.AdmitLocalCall(
            call,
            run,
            occurrence?.Run == run ? occurrence?.Visit : null,
            toolName,
            Now());
        if (toolName == BuiltInTools.Shell)
            PromiseLedger.SelectForecastCall(run, call);
        executionChanges.Changed(run);
        return call;
    }

    internal int DispatchLocalCall(string run, string call)
    {
        if (!OperationAdmitted(run)
            || !dispatchData.DispatchLocalCall(run, call))
            throw new InvalidOperationException("local_operation_uncertain");
        executionChanges.Changed(run);
        return 0;
    }

    internal string InvokeServiceName(string run)
    {
        _ = queries.Get<DemandResourceQuery, Unit>(
            new(run, "tool", "service_name")).Require();
        string call = AdmitLocalCall(run, "service_name");
        dispatchData.CompleteService(call, Now());
        const string result = "orux";
        executionChanges.Changed(run);
        return result;
    }
}
