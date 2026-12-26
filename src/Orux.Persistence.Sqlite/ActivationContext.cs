using Orux.Application;
using Orux.Core;
using static Orux.Persistence.Sqlite.BeliefRevision;
using static Orux.Persistence.Sqlite.BrainInbox;

namespace Orux.Persistence.Sqlite;

internal sealed class ActivationContext(
    SqliteWriteContext writer,
    ExperimentReviews Experiments)
{
    internal Orux.Application.IQueryBus Queries => writer.Queries;

    internal string StimulusKind(BrainReceipt item)
    {
        if (Experiments.ExperimentReference(item) != null)
            return "prediction";
        if (IsLearning(item.EventId))
            return "consolidation";
        if (IsReview(item.EventId))
        {
            lock (writer.Sync)
                if (writer.Promise.BrainPromises.ReadStimulusKind(ReviewId(item.EventId)) is string)
                    return "prediction";
        }
        return IsOperatorEvent(item.EventId) ? "operator" : "followup";
    }
}

internal sealed record HasObservationQuery(BrainReceipt Item)
    : IQuery<bool>;

internal sealed class HasObservationHandler(
    SqliteWriteContext writer,
    ExperimentReviews Experiments)
    : QueryHandler<HasObservationQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(HasObservationQuery message)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
        {
            string key = Experiments.ExperimentReference(item) ?? item.EventId;
            return IsReview(key)
                && writer.Promise.BrainPromises.GetObservationById(ReviewId(key)) is string;
        }
    }
}

internal sealed record ActivationQuery(string Run)
    : IQuery<(BrainReceipt Item, BrainSettings Settings, bool External)>;

internal sealed class ActivationHandler(SqliteWriteContext writer)
    : QueryHandler<ActivationQuery, (BrainReceipt Item, BrainSettings Settings, bool External)>
{
    /// <inheritdoc />
    protected override (BrainReceipt Item, BrainSettings Settings, bool External) Execute(
        ActivationQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
        {
            BrainReceipt item =
                writer.Brain.BrainInbox.Activation(run)
                    .Select(Receipt).SingleOrDefault()
                        ?? throw new ApiError(403, "activation_required");
            return (item, writer.Brain.RequireBrain().Settings, EventGrant(item.EventId) != null);
        }
    }
}

internal sealed record StimulusKindQuery(BrainReceipt Item) : IQuery<string>;

internal sealed class StimulusKindHandler(
    ActivationContext ledger) : QueryHandler<StimulusKindQuery, string>
{
    /// <inheritdoc />
    protected override string Execute(StimulusKindQuery request) =>
        ledger.StimulusKind(request.Item);
}
