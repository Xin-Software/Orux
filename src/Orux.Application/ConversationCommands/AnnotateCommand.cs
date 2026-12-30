using Orux.Core;

namespace Orux.Application.ConversationCommands;

/// <summary>Adds a note to a run.</summary>
public sealed record AnnotateCommand(
    string Owner,
    string Run,
    string Note)
    : ICommand<Annotation>;

internal sealed class AnnotateHandler(
    Catalog Catalog,
    IExecutionStore executionStore,
    IExecutionChanges changes,
    IRunReader runs,
    IExecutionReader executionReader)
    : ISyncCommandHandler<AnnotateCommand, Annotation>
{
    /// <inheritdoc />
    public Result<Annotation> Handle(AnnotateCommand message, CancellationToken cancellation)
    {
        string owner = message.Owner;
        string run = message.Run;
        string note = message.Note;
        Catalog.Secrets.Reject(note);
        runs.RequireRun(owner, run);
        if (executionReader.Annotations(run).Count() == 32)
            throw new ApiError(429, "annotation_capacity");
        changes.Changed(run);
        long sequence = Convert.ToInt64(
            executionStore.NextAnnotationSequence(run));
        executionStore.Annotate(run, sequence, owner, note);
        return Result<Annotation>.Success(new Annotation(sequence, owner, note));
    }
}
