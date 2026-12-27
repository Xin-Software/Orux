using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.LearningCommands;

/// <summary>Requests the release promise operation.</summary>
public sealed record ReleasePromiseCommand(string Id)
    : ICommand<object>;

internal sealed class ReleasePromiseHandler(
    PromisesReader promisesReader,
    BrainTables brainTables,
    PromiseTables promiseTables)
    : ICommandHandler<ReleasePromiseCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ReleasePromiseCommand message, CancellationToken cancellation)
    {
        string id = message.Id;
        if (promiseTables.BrainPromises.UpdateReleasePromise(
                Now(),
                id,
                ReviewPrefix + id,
                ReconsiderPrefix + id) == 0)
            throw new ApiError(409, "promise_conflict");
        brainTables.BrainInbox.UpdateReleasePromise(ReviewPrefix + id, ReconsiderPrefix + id);
        return Result<object>.Success(
            promisesReader.Read(new PromisesQuery(id, Offset: 0, Limit: 100)).Single());
    }
}
