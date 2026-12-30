using static Orux.Application.Runs.RunFacts;

namespace Orux.Application.Runs.Commands;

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
    IInteractionStore questions,
    IRunMetadataReader metadata,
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
            && questions.ResponseKey(id, owner) == message.Key)
            return Result<Decision>.Success(interaction);
        if (interaction.State != "pending" || message.Revision != 1 || DateTimeOffset.Parse(
            interaction.ExpiresAt) <= DateTimeOffset.UtcNow)
            throw new ApiError(
                409,
                "interaction_closed_or_stale");
        ValidateResponse(interaction, response);
        questions.ResolveQuestion(id, response, message.Key, owner);
        changes.DescendantProjectionChanged(interaction.RunId);
        if ((string?)metadata.GetStateById(interaction.RunId) == "suspended")
            executionLifecycle.Change(
                interaction.RunId,
                "resuming");
        return Result<Decision>.Success(reader.Questions(owner, id, null).Single());
    }
}
