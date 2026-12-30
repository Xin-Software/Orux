using static Orux.Application.RunManagement.RunDispatch;
using Orux.Core;

namespace Orux.Application.RunCommands;

/// <summary>Records a response to an interaction.</summary>
public sealed record RespondToInteractionCommand(
    string Owner,
    string Id,
    string Response,
    long Revision,
    string Key)
    : ICommand<Decision>;

internal sealed class RespondToInteractionHandler(
    Catalog Catalog,
    IExecutionStore executionStore,
    IExecutionChanges changes,
    InteractionReader reader,
    ExecutionLifecycle executionLifecycle)
    : ISyncCommandHandler<RespondToInteractionCommand, Decision>
{
    /// <inheritdoc />
    public Result<Decision> Handle(
        RespondToInteractionCommand message,
        CancellationToken cancellation)
    {
        string owner = message.Owner;
        string id = message.Id;
        string response = message.Response;
        Catalog.Secrets.Reject(response);
        Decision interaction = reader.Questions(owner, id, null).SingleOrDefault()
            ?? throw new ApiError(
                404,
                "unknown_interaction");
        if (interaction.State == "resolved"
            && interaction.Response == response
            && message.Revision == 1
            && executionStore.ResponseKey(id, owner) == message.Key)
            return Result<Decision>.Success(interaction);
        if (interaction.State != "pending" || message.Revision != 1 || DateTimeOffset.Parse(
            interaction.ExpiresAt) <= DateTimeOffset.UtcNow)
            throw new ApiError(
                409,
                "interaction_closed_or_stale");
        ValidateResponse(interaction, response);
        executionStore.ResolveQuestion(id, response, message.Key, owner);
        changes.DescendantProjectionChanged(interaction.RunId);
        if ((string?)executionStore.GetStateById(interaction.RunId) == "suspended")
            executionLifecycle.Change(
                interaction.RunId,
                "resuming");
        return Result<Decision>.Success(reader.Questions(owner, id, null).Single());
    }
}
