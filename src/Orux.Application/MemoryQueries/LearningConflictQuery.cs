using Orux.Core;
using static Orux.Application.Ledger.MemoryRecallIndex;

namespace Orux.Application.MemoryQueries;

/// <summary>Requests learning conflict data.</summary>
public sealed record LearningConflictQuery(BrainReceipt Item, string Id)
    : IQuery<object>;

internal sealed class LearningConflictHandler(
    ActivationReader activationReader,
    LedgerStorage writer,
    DocumentLibrary Documents,
    PersonalLearning ledger)
    : IQueryHandler<LearningConflictQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(LearningConflictQuery message, CancellationToken cancellation)
    {
        string id = message.Id;
        lock (writer.Sync)
        {
            (_, BrainSettings settings, bool external) = activationReader.Read(
                new ActivationQuery(message.Item.RunId!));
            StoredDocument current = Documents.ReadDocument("local", id);
            if (external || current.EvidenceEvents == null)
                throw new ApiError(403, "forbidden");
            if (FitEvidence([current], settings.RecallLimit).Length == 0)
                return Result<object>.Success(
                    new { error = "document_conflict", id, current.Revision });
            ledger.RecordLearningReads(message.Item, [current]);
            return Result<object>.Success(new { error = "document_conflict", current });
        }
    }
}
