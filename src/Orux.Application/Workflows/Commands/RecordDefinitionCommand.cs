namespace Orux.Application.Workflows.Commands;

/// <summary>Requests record definition.</summary>
public sealed record RecordDefinitionCommand(
    DefinitionFile File,
    bool Published)
    : ICommand<int>;

internal sealed class RecordDefinitionHandler(
    IWorkflowStore workflowStore,
    PublicationJournal publicationJournal)
    : ISyncCommandHandler<RecordDefinitionCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RecordDefinitionCommand message, CancellationToken cancellation)
    {
        workflowStore.WriteDefinition(message.File, message.Published);
        if (message.Published)
            publicationJournal.CompletePublication(message.File);
        return Result<int>.Success(0);
    }
}
