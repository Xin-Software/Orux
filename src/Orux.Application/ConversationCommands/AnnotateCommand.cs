using Orux.Core;

namespace Orux.Application.ConversationCommands;

internal sealed record AnnotateCommand(
    string Owner,
    string Run,
    string Note)
    : ICommand<Annotation>;

internal sealed class AnnotateHandler(
    Catalog Catalog,
    ExecutionTables executionTables,
    LedgerStorage writer,
    LedgerExecutionRecords ledger)
    : ICommandHandler<AnnotateCommand, Annotation>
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
        writer.Changed(run);
        long sequence = Convert.ToInt64(
            executionTables.Annotations.ReadAnnotate(run));
        executionTables.Annotations.InsertAnnotate(run, sequence, owner, note);
        return Result<Annotation>.Success(new Annotation(sequence, owner, note));
    }
}
