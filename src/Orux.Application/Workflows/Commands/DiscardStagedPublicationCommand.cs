namespace Orux.Application.Workflows.Commands;

internal sealed record DiscardStagedPublicationCommand(
    DefinitionFile File)
    : ICommand<int>;

internal sealed class DiscardStagedPublicationHandler(
    PublicationJournal publicationJournal)
    : ISyncCommandHandler<DiscardStagedPublicationCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(
        DiscardStagedPublicationCommand message,
        CancellationToken cancellation)
    {
        DefinitionFile file = message.File;
        return Result<int>.Success(publicationJournal.ClearPublication(file.Id));
    }
}
