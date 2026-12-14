using Elsa.Workflows;
using Elsa.Workflows.Runtime;
using Elsa.Workflows.Runtime.Entities;

namespace Orux.Workflows;

/// <summary>Discards the engine's optional execution history.</summary>
/// <remarks>
/// DefaultCommitStateHandler still persists bookmarks, variables, and workflow state and
/// clears the native per-turn diagnostic buffers.
/// </remarks>
public sealed class DisabledEngineDiagnostics :
    ILogRecordSink<ActivityExecutionRecord>,
    ILogRecordSink<WorkflowExecutionLogRecord>
{
    /// <summary>Completes without storing the execution logs.</summary>
    public Task PersistExecutionLogsAsync(
        WorkflowExecutionContext context,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;
}
