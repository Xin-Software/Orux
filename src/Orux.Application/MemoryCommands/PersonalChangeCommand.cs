using static Orux.Application.Learning.PersonalLearning;
using System.Security.Cryptography;
using System.Text.Json;
using Orux.Core;

namespace Orux.Application.MemoryCommands;

/// <summary>Requests the personal change operation.</summary>
public sealed record PersonalChangeCommand(
    BrainReceipt Item,
    string Operation,
    Discovery Change,
    string? Model)
    : ICommand<object>;

internal sealed class PersonalChangeHandler(
    ActivationReader activationReader,
    LearningChanges Changes,
    ReferenceCollection ResearchQueries,
    LearningTypes learningTypes,
    LearningReads learningReads,
    PersonalLearning ledger)
    : ISyncCommandHandler<PersonalChangeCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(PersonalChangeCommand message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        Discovery change = message.Change;
        if (activationReader.Read(new ActivationQuery(item.RunId!)).External)
            throw new ApiError(403, "forbidden");
        string digest = Convert.ToHexString(
            SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(change)));
        if (Changes.ReplayLearning(item.EventId, message.Operation, digest) is { } saved)
            return Result<object>.Success(
                saved.Length == 0 ? new { forgotten = true } : saved.Single());
        StoredDocument? prior = change.Id is { } id
            ? ledger.CheckLearningRevision(item, id, change.ExpectedRevision) : null;
        if (change.Name is FindingType or KnowledgeType)
            learningTypes.EnsureFindingType(item, change);
        (Discovery resolved, string[] events, List<SourceReference> citations) =
            ledger.ResolveEvidence(item, change, prior);
        StoredDocument result = Changes.LearnDocument(
            item,
            resolved,
            events,
            message.Operation,
            message.Model);
        learningReads.RecordLearningReads(item, [result]);
        return Result<object>.Success(ResearchQueries.Cite(result, citations));
    }
}
