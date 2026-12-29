using Orux.Core;

namespace Orux.Application.ConversationCommands;

internal sealed record AnnotateCommand(
    string Owner,
    string Run,
    string Note)
    : ICommand<Annotation>;

internal sealed class AnnotateHandler(
    Catalog Catalog,
    IExecutionStore executionStore,
    IExecutionChanges changes,
    LedgerExecutionRecords ledger)
    : ISyncCommandHandler<AnnotateCommand, Annotation>
{
    /// <inheritdoc />
    public Result<Annotation> Handle(AnnotateCommand message, CancellationToken cancellation)
    {
        string owner = message.Owner;
        string run = message.Run;
        string note = message.Note;
        Catalog.Secrets.Reject(note);
        List<Annotation> prior = ledger.Annotations(owner, run);
        if (prior.Count == 32)
            throw new ApiError(429, "annotation_capacity");
        changes.Changed(run);
        long sequence = Convert.ToInt64(
            executionStore.NextAnnotationSequence(run));
        executionStore.Annotate(run, sequence, owner, note);
        return Result<Annotation>.Success(new Annotation(sequence, owner, note));
    }
}
