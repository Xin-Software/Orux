using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.LearningCommands;

/// <summary>Requests the record promise operation.</summary>
public sealed record RecordPromiseCommand(
    string Id,
    BrainPromise Promise,
    string? SourceEventId)
    : ICommand<object>;

internal sealed class RecordPromiseHandler(
    PromisesReader promisesReader,
    BrainTables brainTables,
    LedgerStorage writer,
    LedgerRunLifecycle runs,
    PromiseLedger ledger)
    : ICommandHandler<RecordPromiseCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(RecordPromiseCommand message, CancellationToken cancellation)
    {
        string id = message.Id;
        BrainReceipt source =
            brainTables.BrainInbox.RecordPromise(Fields.Key(message.SourceEventId ?? id))
                .Select(Receipt).SingleOrDefault()
                ?? throw new ApiError(404, "unknown_source");
        ledger.InsertPromise(source, id, message.Promise);
        writer.AfterCommit(runs.Wake);
        return Result<object>.Success(
            promisesReader.Read(new PromisesQuery(id, Offset: 0, Limit: 100)).Single());
    }
}
