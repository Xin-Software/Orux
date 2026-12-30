using Orux.Core;
using static Orux.Application.Brain.BrainInbox;
using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.LearningCommands;

/// <summary>Requests the release promise operation.</summary>
public sealed record ReleasePromiseCommand(string Id)
    : ICommand<object>;

internal sealed class ReleasePromiseHandler(
    PromisesReader promisesReader,
    IBrainStore brainStore,
    IPromiseStore promiseStore)
    : ISyncCommandHandler<ReleasePromiseCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ReleasePromiseCommand message, CancellationToken cancellation)
    {
        string id = message.Id;
        if (!promiseStore.Release(
                Now(),
                id,
                ReviewPrefix + id,
                ReconsiderPrefix + id))
            throw new ApiError(409, "promise_conflict");
        brainStore.CancelReviews(ReviewPrefix + id, ReconsiderPrefix + id);
        return Result<object>.Success(
            promisesReader.Read(new PromisesQuery(id, Offset: 0, Limit: 100)).Single());
    }
}
