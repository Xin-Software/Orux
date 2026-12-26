namespace Orux.Workflows;

/// <summary>Performs periodic maintenance for workflow execution.</summary>
public interface IExecutionMaintenance
{
    /// <summary>Runs one maintenance poll.</summary>
    Task PollAsync(CancellationToken cancellationToken);
}

/// <summary>Provides access to durable integration receipts for workflow resumption.</summary>
/// <param name="Workflow">The workflow associated with the integration.</param>
/// <param name="Read">Reads a receipt by identifier.</param>
/// <param name="ActivityKind">The activity kind that consumes the receipt.</param>
/// <param name="Ready">Checks whether the receipt is ready.</param>
public sealed record ResumeInput(
    string Workflow,
    Func<string, string> Read,
    string ActivityKind,
    Func<string, bool> Ready
);

/// <summary>Specifies the concurrency available for workflow execution.</summary>
/// <param name="Slots">The number of concurrent execution slots.</param>
public sealed record ExecutionConcurrency(int Slots);
