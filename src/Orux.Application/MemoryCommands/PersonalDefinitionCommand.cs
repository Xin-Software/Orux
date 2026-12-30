using System.Security.Cryptography;
using System.Text.Json;
using Orux.Core;

namespace Orux.Application.MemoryCommands;

/// <summary>Requests the personal definition operation.</summary>
public sealed record PersonalDefinitionCommand(
    BrainReceipt Item,
    string Operation,
    DocumentDefinition Definition)
    : ICommand<DocumentDefinition>;

internal sealed class PersonalDefinitionHandler(
    ActivationReader activationReader,
    LearningTypes learningTypes,
    LearningChanges Changes)
    : ISyncCommandHandler<PersonalDefinitionCommand, DocumentDefinition>
{
    /// <inheritdoc />
    public Result<DocumentDefinition> Handle(
        PersonalDefinitionCommand message,
        CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        DocumentDefinition definition = message.Definition;
        if (activationReader.Read(new ActivationQuery(item.RunId!)).External)
            throw new ApiError(403, "forbidden");
        string digest = Convert.ToHexString(
            SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(definition)));
        if (Changes.ReplayLearning(item.EventId, message.Operation, digest) == null)
            learningTypes.LearnType(
                item.EventId,
                new(definition.Name, definition.Version, default),
                definition);
        return Result<DocumentDefinition>.Success(definition);
    }
}
