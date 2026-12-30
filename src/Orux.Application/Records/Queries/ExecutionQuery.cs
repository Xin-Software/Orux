using System.Text.Json;

namespace Orux.Application.Records.Queries;

/// <summary>Reads execution.</summary>
public sealed record ExecutionQuery(string Owner, string Id)
    : IQuery<ExecutionRecord>;

internal sealed class ExecutionHandler(ExecutionDetailsReader reader)
    : ISyncQueryHandler<ExecutionQuery, ExecutionRecord>
{
    /// <inheritdoc />
    public Result<ExecutionRecord> Handle(
        ExecutionQuery message,
        CancellationToken cancellation) =>
        Result<ExecutionRecord>.Success(reader.Read(message));
}

internal sealed class ExecutionDetailsReader(
    IRunReader runs,
    IRunMetadataReader runData,
    IWorkflowStateReader workflowData,
    AccountingReader accounting)
{
    internal ExecutionRecord Read(ExecutionQuery message)
    {
        string id = message.Id;
        Run run = runs.RequireRun(message.Owner, id);
        (string Updated, string? Checkpoint, string? Parent, string? Visit) metadata =
            runData.Execution(id)
                .Select(r => (r.Updated, r.CheckpointAt, r.Parent, r.Visit)).Single();
        string? terminal = workflowData.ReadBlockValue(id, "reply.operation");
        OperationalValue<JsonElement>? operation = terminal == null
            ? (OperationalValue<JsonElement>?)null
            : JsonSerializer.Deserialize<OperationalValue<JsonElement>>(
                terminal,
                WorkflowDesign.Json);
        string? resultCase = operation switch
        {
            OperationalFailure => "failure",
            OperationalCancelled => "cancelled",
            _ => run.State == "completed" ? "success" : null
        };
        JsonElement? failure = operation is OperationalFailure failed
            ? JsonSerializer.SerializeToElement(failed, JsonSerializerOptions.Web)
            : null;
        JsonElement? cancellation = operation is OperationalCancelled cancelled
            ? JsonSerializer.SerializeToElement(cancelled, JsonSerializerOptions.Web)
            : null;
        return new(
            id,
            run.Workflow,
            run.WorkflowVersion,
            run.State,
            run.CreatedAt,
            metadata.Updated,
            metadata.Checkpoint,
            metadata.Parent,
            metadata.Visit,
            run.Outcome,
            run.Result,
            run.Reason,
            accounting.UsageForRun(id),
            resultCase,
            failure,
            cancellation);
    }
}
