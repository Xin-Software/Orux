namespace Orux.Application.Workflows.Commands;

internal sealed record FinishWorkflowPublicationCommand(
    DefinitionFile File)
    : ICommand<WorkflowDraft>, IRecoverableCommand;

internal sealed class FinishWorkflowPublicationHandler(
    IWorkflowStore workflowStore,
    PublicationJournal publicationJournal)
    : ISyncCommandHandler<FinishWorkflowPublicationCommand, WorkflowDraft>
{
    /// <inheritdoc />
    public Result<WorkflowDraft> Handle(
        FinishWorkflowPublicationCommand message,
        CancellationToken cancellation)
    {
        DefinitionFile file = message.File;
        workflowStore.WriteDefinition(file, true);
        return Result<WorkflowDraft>.Success(publicationJournal.CompletePublication(file)!);
    }
}
