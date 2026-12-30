namespace Orux.Application.WorkflowExecution;

internal sealed partial class WorkflowCalls(
    AdmissionReceipts admissions,
    ICommandBus commands,
    IQueryBus queries,
    WorkflowPolicyReader workflowReader) : IWorkflowInvocations
{
}
