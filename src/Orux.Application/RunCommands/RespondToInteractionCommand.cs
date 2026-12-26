using static Orux.Application.Ledger.LedgerRunLifecycle;
using Orux.Core;

namespace Orux.Application.RunCommands;

internal sealed record RespondToInteractionCommand(
    string Owner,
    string Id,
    string Response,
    long Revision,
    string Key)
    : ICommand<Decision>;

internal sealed class RespondToInteractionHandler(
    Catalog Catalog,
    ExecutionTables executionTables,
    LedgerStorage writer,
    LedgerBlockState Blocks,
    LedgerRunLifecycle ledger)
    : ICommandHandler<RespondToInteractionCommand, Decision>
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
        Decision interaction = ledger.Interactions(
            owner,
            id).SingleOrDefault() ?? throw new ApiError(
                404,
                "unknown_interaction");
        if (interaction.State == "resolved"
            && interaction.Response == response
            && message.Revision == 1
            && executionTables.BlockQuestions.ReadRespond(id, owner) as string == message.Key)
            return Result<Decision>.Success(interaction);
        if (interaction.State != "pending" || message.Revision != 1 || DateTimeOffset.Parse(
            interaction.ExpiresAt) <= DateTimeOffset.UtcNow)
            throw new ApiError(
                409,
                "interaction_closed_or_stale");
        ValidateResponse(interaction, response);
        executionTables.BlockQuestions.UpdateRespond(id, response, message.Key, owner);
        writer.DescendantProjectionChanged(interaction.RunId);
        if ((string?)executionTables.Runs.GetStateById(interaction.RunId) == "suspended")
            ledger.Change(
                interaction.RunId,
                "resuming");
        return Result<Decision>.Success(Blocks.Questions(owner, id, null).Single());
    }
}
