using static Orux.Application.Runs.RunFacts;

namespace Orux.Application.ToolExecution;

internal sealed class LocalCallAdmission(
    IExecutionChanges executionChanges,
    IDispatchStore dispatchData,
    IRunMetadataReader metadata,
    Catalog Catalog,
    ExecutionLimits Limits,
    CommitmentPlanning commitments,
    ResourceAccessReader resources,
    WorkflowPolicyReader workflowReader)
{
    internal bool OperationAdmitted(string run) => workflowReader.InvocationPolicyCurrent(run) &&
        OperationScope.CanAdmit(
            run,
            metadata.GetStateById(run));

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
            commitments.SelectForecastCall(run, call);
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
        _ = resources.Read(new(run, "tool", "service_name"));
        string call = AdmitLocalCall(run, "service_name");
        dispatchData.CompleteService(call, Now());
        const string result = "orux";
        executionChanges.Changed(run);
        return result;
    }
}
