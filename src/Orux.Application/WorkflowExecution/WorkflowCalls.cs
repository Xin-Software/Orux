using Orux.Core;

namespace Orux.Application.WorkflowExecution;

internal sealed partial class WorkflowCalls(
    ICommandBus commands,
    IExecutionStore executionData,
    IQueryBus queries,
    IResourceAccounting accounting,
    WorkflowPolicyReader workflowReader) : IWorkflowInvocations
{
}
