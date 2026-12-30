using System.Text.Json.Nodes;

namespace Orux.Application.Learning.Commands;

/// <summary>Records learning evidence and returns related experiences data.</summary>
public sealed record RelatedExperiencesCommand(
    BrainReceipt Item,
    JsonObject Request) : ICommand<object?>;

internal sealed class RelatedExperiencesHandler(
    ExperienceSearch ledger) : ISyncCommandHandler<RelatedExperiencesCommand, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(
        RelatedExperiencesCommand request,
        CancellationToken cancellation) =>
        Result<object?>.Success(ledger.RelatedExperiences(request.Item, request.Request));
}
