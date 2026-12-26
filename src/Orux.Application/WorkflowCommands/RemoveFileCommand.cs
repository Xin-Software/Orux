namespace Orux.Application.WorkflowCommands;

internal sealed record RemoveFileCommand(string Id)
    : ICommand<int>;

internal sealed class RemoveFileHandler(WorkflowTables workflowTables)
    : ICommandHandler<RemoveFileCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RemoveFileCommand message, CancellationToken cancellation)
    {
        string id = message.Id;
        return Result<int>.Success(workflowTables.WorkflowFiles.Remove(id));
    }
}
