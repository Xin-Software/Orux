namespace Orux.Application.Workflows.Commands;

internal sealed record PutBlockValueCommand(
    string Run,
    string Key,
    string Value)
    : ICommand<int>;

internal sealed class PutBlockValueHandler(
    IWorkflowStateStore workflowData,
    IExecutionChanges changes,
    Catalog Catalog)
    : ISyncCommandHandler<PutBlockValueCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(PutBlockValueCommand message, CancellationToken cancellation)
    {
        int count = workflowData.PutBlockValue(
                        message.Run,
                        message.Key,
                        Catalog.Secrets.Redact(
                            message.Value));
        if (message.Key is "reply.outcome" or "reply.operation")
            changes.ChildProjectionChanged(message.Run);
        return Result<int>.Success(count);
    }
}
