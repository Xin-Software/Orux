using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class WorkflowCalls(
    ICommandBus commands,
    IExecutionStore executionData,
    IQueryBus queries,
    IResourceAccounting accounting,
    InvocationHistory invocationHistory,
    WorkflowPolicy workflowPolicy,
    WorkflowSubscriptions workflowSubscriptions) : IWorkflowCallsProjection,
    IWorkflowInvocations
{
}
