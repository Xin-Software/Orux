namespace Orux.Application.WorkflowCommands;

internal sealed record RemoveFileCommand(string Id)
    : ICommand<int>;

internal sealed class RemoveFileHandler(IWorkflowStore workflowStore)
    : ISyncCommandHandler<RemoveFileCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RemoveFileCommand message, CancellationToken cancellation)
    {
        string id = message.Id;
        return Result<int>.Success(workflowStore.Remove(id));
    }
}
