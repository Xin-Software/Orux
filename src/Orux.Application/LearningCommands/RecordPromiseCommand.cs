using Orux.Core;

namespace Orux.Application.LearningCommands;

/// <summary>Requests the record promise operation.</summary>
public sealed record RecordPromiseCommand(
    string Id,
    BrainPromise Promise,
    string? SourceEventId)
    : ICommand<object>;

internal sealed class RecordPromiseHandler(
    PromisesReader promisesReader,
    IBrainStore brainStore,
    ICommitActions commit,
    RunSignals runSignals,
    CommitmentPlanning ledger)
    : ISyncCommandHandler<RecordPromiseCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(RecordPromiseCommand message, CancellationToken cancellation)
    {
        string id = message.Id;
        BrainReceipt source =
            brainStore.RecordPromise(Fields.Key(message.SourceEventId ?? id))
                .SingleOrDefault()
                ?? throw new ApiError(404, "unknown_source");
        ledger.InsertPromise(source, id, message.Promise);
        commit.AfterCommit(runSignals.Wake);
        return Result<object>.Success(
            promisesReader.Read(new PromisesQuery(id, Offset: 0, Limit: 100)).Single());
    }
}
