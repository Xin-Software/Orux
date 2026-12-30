using Orux.Core;
using static Orux.Application.Ledger.MemoryRecallIndex;

namespace Orux.Application.MemoryCommands;

/// <summary>Records learning evidence and returns learning conflict data.</summary>
public sealed record LearningConflictCommand(BrainReceipt Item, string Id)
    : ICommand<object>;

internal sealed class LearningConflictHandler(
    ActivationReader activationReader,
    DocumentLibrary Documents,
    LearningReads learningReads)
    : ISyncCommandHandler<LearningConflictCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(LearningConflictCommand message, CancellationToken cancellation)
    {
        string id = message.Id;
        (_, BrainSettings settings, bool external) = activationReader.Read(
            new ActivationQuery(message.Item.RunId!));
        StoredDocument current = Documents.ReadDocument("local", id);
        if (external || current.EvidenceEvents == null)
            throw new ApiError(403, "forbidden");
        if (FitEvidence([current], settings.RecallLimit).Length == 0)
            return Result<object>.Success(
                new { error = "document_conflict", id, current.Revision });
        learningReads.RecordLearningReads(message.Item, [current]);
        return Result<object>.Success(new { error = "document_conflict", current });
    }
}
