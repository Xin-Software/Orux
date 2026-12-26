namespace Orux.Core.Storage;

internal abstract class BrainPromisesMap
{
    internal sealed class CallForecastsRow
    {
        internal string? TaskKey { get; init; }
        internal string? Evaluation { get; init; }
        internal long? Reported { get; init; }
        internal string? Intention { get; init; }
        internal string? CommandComparison { get; init; }
        internal string? DesiredOutcome { get; init; }
        internal string? Procedure { get; init; }
        internal string Id { get; init; } = null!;
        internal string Created { get; init; } = null!;
        internal string Prediction { get; init; } = null!;
        internal long Confidence { get; init; }
        internal string Criteria { get; init; } = null!;
    }

    internal sealed class PromisesRow
    {
        internal string? Delivery { get; init; }
        internal string? Closed { get; init; }
        internal string? Observation { get; init; }
        internal string? Observed { get; init; }
        internal string? Evaluation { get; init; }
        internal string? Evaluated { get; init; }
        internal string? ReviewState { get; init; }
        internal string? ReviewRun { get; init; }
        internal string? Event { get; init; }
        internal string? ReconsiderState { get; init; }
        internal string? ReconsiderRun { get; init; }
        internal string? Call { get; init; }
        internal string? TaskKey { get; init; }
        internal string? Child { get; init; }
        internal string? CommandComparison { get; init; }
        internal string? TaskState { get; init; }
        internal string Id { get; init; } = null!;
        internal string Thread { get; init; } = null!;
        internal string Source { get; init; } = null!;
        internal string Proposal { get; init; } = null!;
        internal string Created { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal sealed class RelatedPredictionsRow
    {
        internal string? Evaluation { get; init; }
        internal string? Observation { get; init; }
        internal string? DesiredOutcome { get; init; }
        internal string Id { get; init; } = null!;
        internal string Prediction { get; init; } = null!;
        internal long Confidence { get; init; }
    }

    internal sealed class OutstandingObligationsRow
    {
        internal string? ReviewAt { get; init; }
        internal string? Focus { get; init; }
        internal string Id { get; init; } = null!;
        internal string Objective { get; init; } = null!;
        internal string Kind { get; init; } = null!;
        internal string Thread { get; init; } = null!;
        internal string Event { get; init; } = null!;
    }

    internal sealed class QueueReviewsRow
    {
        internal string? Observation { get; init; }
        internal string? Kind { get; init; }
        internal string Id { get; init; } = null!;
        internal string Thread { get; init; } = null!;
        internal string Objective { get; init; } = null!;
        internal bool Reconsider { get; init; }
        internal string Version { get; init; } = null!;
        internal string Event { get; init; } = null!;
    }

    internal sealed class ActivePredictionsRow
    {
        internal string Id { get; init; } = null!;
        internal string Proposal { get; init; } = null!;
    }

    internal abstract List<ActivePredictionsRow> ActivePredictions(
        string eventId,
        string conversationId,
        string? subject);
    internal abstract List<CallForecastsRow> CallForecasts(string run, string call);
    internal abstract object? GetEvaluationById(string id);
    internal abstract object? GetObservationById(string id);
    internal abstract List<OutstandingObligationsRow> OutstandingObligations(
        string? thread,
        int limit);
    internal abstract List<PromisesRow> Promises(
        string reviewPrefix,
        string? id,
        long offset,
        string reconsiderPrefix,
        int limit);
    internal abstract List<QueueReviewsRow> QueueReviews(string now, string reviewPrefix);
    internal abstract long? ReadInsertPromise(string id, string proposal, string eventId);
    internal abstract object? ReadOfferReview(string id);
    internal abstract object? ReadResourcePressure();
    internal abstract long ReadResourcePressureCount();
    internal abstract object? ReadStimulusKind(string id);
    internal abstract List<RelatedPredictionsRow> RelatedPredictions(string eventId);
    internal abstract List<string> Responsibilities(string id);
    internal abstract int InsertPromise(
        string id,
        string thread,
        string? source,
        string proposal,
        string now);
    internal abstract int UpdateConfirmDelivery(
        string eventId,
        string closed,
        string id,
        string conversationId,
        string state);
    internal abstract int UpdateEvaluatePrediction(string outcome, string evaluated, string id);
    internal abstract int UpdateQueueReview(string itemId);
    internal abstract int UpdateQueueReviewObservation(
        string observation,
        string now,
        string itemId);
    internal abstract int UpdateReleasePromise(
        string now,
        string id,
        string reviewEvent,
        string reconsiderEvent);
}
