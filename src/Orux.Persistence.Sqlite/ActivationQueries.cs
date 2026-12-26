using Orux.Core;
using static Orux.Persistence.Sqlite.BeliefCommands;
using static Orux.Persistence.Sqlite.BrainInbox;

namespace Orux.Persistence.Sqlite;

internal sealed class ActivationQueries(
    SqliteWriteContext writer,
    ExperimentCommands Experiments)
{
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

    internal bool HasObservation(BrainReceipt item)
    {
        lock (writer.Sync)
        {
            string key = Experiments.ExperimentReference(item) ?? item.EventId;
            return IsReview(key)
                && writer.Promise.BrainPromises.GetObservationById(ReviewId(key)) is string;
        }
    }

    internal (BrainReceipt Item, BrainSettings Settings, bool External) Activation(string run)
    {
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
