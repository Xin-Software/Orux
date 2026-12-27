namespace Orux.Core.Storage;

/// <summary>Defines storage operations for brain promises.</summary>
public abstract class BrainPromisesMap
{
    /// <summary>Projects call forecasts data from brain promises.</summary>
    public sealed class CallForecastsRow
    {
        /// <summary>Gets the task key.</summary>
        public string? TaskKey { get; init; }
        /// <summary>Gets the evaluation.</summary>
        public string? Evaluation { get; init; }
        /// <summary>Gets the reported.</summary>
        public long? Reported { get; init; }
        /// <summary>Gets the intention.</summary>
        public string? Intention { get; init; }
        /// <summary>Gets the command comparison.</summary>
        public string? CommandComparison { get; init; }
        /// <summary>Gets the desired outcome.</summary>
        public string? DesiredOutcome { get; init; }
        /// <summary>Gets the procedure.</summary>
        public string? Procedure { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the created.</summary>
        public string Created { get; init; } = null!;
        /// <summary>Gets the prediction.</summary>
        public string Prediction { get; init; } = null!;
        /// <summary>Gets the confidence.</summary>
        public long Confidence { get; init; }
        /// <summary>Gets the criteria.</summary>
        public string Criteria { get; init; } = null!;
    }

    /// <summary>Projects promises data from brain promises.</summary>
    public sealed class PromisesRow
    {
        /// <summary>Gets the delivery.</summary>
        public string? Delivery { get; init; }
        /// <summary>Gets the closed.</summary>
        public string? Closed { get; init; }
        /// <summary>Gets the observation.</summary>
        public string? Observation { get; init; }
        /// <summary>Gets the observed.</summary>
        public string? Observed { get; init; }
        /// <summary>Gets the evaluation.</summary>
        public string? Evaluation { get; init; }
        /// <summary>Gets the evaluated.</summary>
        public string? Evaluated { get; init; }
        /// <summary>Gets the review state.</summary>
        public string? ReviewState { get; init; }
        /// <summary>Gets the review run.</summary>
        public string? ReviewRun { get; init; }
        /// <summary>Gets the event.</summary>
        public string? Event { get; init; }
        /// <summary>Gets the reconsider state.</summary>
        public string? ReconsiderState { get; init; }
        /// <summary>Gets the reconsider run.</summary>
        public string? ReconsiderRun { get; init; }
        /// <summary>Gets the call.</summary>
        public string? Call { get; init; }
        /// <summary>Gets the task key.</summary>
        public string? TaskKey { get; init; }
        /// <summary>Gets the child.</summary>
        public string? Child { get; init; }
        /// <summary>Gets the command comparison.</summary>
        public string? CommandComparison { get; init; }
        /// <summary>Gets the task state.</summary>
        public string? TaskState { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the thread.</summary>
        public string Thread { get; init; } = null!;
        /// <summary>Gets the source.</summary>
        public string Source { get; init; } = null!;
        /// <summary>Gets the proposal.</summary>
        public string Proposal { get; init; } = null!;
        /// <summary>Gets the created.</summary>
        public string Created { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
    }

    /// <summary>Projects related predictions data from brain promises.</summary>
    public sealed class RelatedPredictionsRow
    {
        /// <summary>Gets the evaluation.</summary>
        public string? Evaluation { get; init; }
        /// <summary>Gets the observation.</summary>
        public string? Observation { get; init; }
        /// <summary>Gets the desired outcome.</summary>
        public string? DesiredOutcome { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the prediction.</summary>
        public string Prediction { get; init; } = null!;
        /// <summary>Gets the confidence.</summary>
        public long Confidence { get; init; }
    }

    /// <summary>Projects outstanding obligations data from brain promises.</summary>
    public sealed class OutstandingObligationsRow
    {
        /// <summary>Gets the review at.</summary>
        public string? ReviewAt { get; init; }
        /// <summary>Gets the focus.</summary>
        public string? Focus { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the objective.</summary>
        public string Objective { get; init; } = null!;
        /// <summary>Gets the kind.</summary>
        public string Kind { get; init; } = null!;
        /// <summary>Gets the thread.</summary>
        public string Thread { get; init; } = null!;
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
    }

    /// <summary>Projects queue reviews data from brain promises.</summary>
    public sealed class QueueReviewsRow
    {
        /// <summary>Gets the observation.</summary>
        public string? Observation { get; init; }
        /// <summary>Gets the kind.</summary>
        public string? Kind { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the thread.</summary>
        public string Thread { get; init; } = null!;
        /// <summary>Gets the objective.</summary>
        public string Objective { get; init; } = null!;
        /// <summary>Indicates whether reconsider applies.</summary>
        public bool Reconsider { get; init; }
        /// <summary>Gets the version.</summary>
        public string Version { get; init; } = null!;
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
    }

    /// <summary>Projects active predictions data from brain promises.</summary>
    public sealed class ActivePredictionsRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the proposal.</summary>
        public string Proposal { get; init; } = null!;
    }

    /// <summary>Returns active predictions for brain promises.</summary>
    public abstract List<ActivePredictionsRow> ActivePredictions(
        string eventId,
        string conversationId,
        string? subject);
    /// <summary>Returns call forecasts for brain promises.</summary>
    public abstract List<CallForecastsRow> CallForecasts(string run, string call);
    /// <summary>Gets evaluation by identifier.</summary>
    public abstract object? GetEvaluationById(string id);
    /// <summary>Gets observation by identifier.</summary>
    public abstract object? GetObservationById(string id);
    /// <summary>Returns outstanding obligations for brain promises.</summary>
    public abstract List<OutstandingObligationsRow> OutstandingObligations(
        string? thread,
        int limit);
    /// <summary>Returns promises for brain promises.</summary>
    public abstract List<PromisesRow> Promises(
        string reviewPrefix,
        string? id,
        long offset,
        string reconsiderPrefix,
        int limit);
    /// <summary>Returns queue reviews for brain promises.</summary>
    public abstract List<QueueReviewsRow> QueueReviews(string now, string reviewPrefix);
    /// <summary>Reads brain promises data for insert promise.</summary>
    public abstract long? ReadInsertPromise(string id, string proposal, string eventId);
    /// <summary>Reads brain promises data for offer review.</summary>
    public abstract object? ReadOfferReview(string id);
    /// <summary>Reads brain promises data for resource pressure.</summary>
    public abstract object? ReadResourcePressure();
    /// <summary>Reads brain promises data for resource pressure count.</summary>
    public abstract long ReadResourcePressureCount();
    /// <summary>Reads brain promises data for stimulus kind.</summary>
    public abstract object? ReadStimulusKind(string id);
    /// <summary>Returns related predictions for brain promises.</summary>
    public abstract List<RelatedPredictionsRow> RelatedPredictions(string eventId);
    /// <summary>Returns responsibilities for brain promises.</summary>
    public abstract List<string> Responsibilities(string id);
    /// <summary>Inserts brain promises data for promise.</summary>
    public abstract int InsertPromise(
        string id,
        string thread,
        string? source,
        string proposal,
        string now);
    /// <summary>Updates brain promises data for confirm delivery.</summary>
    public abstract int UpdateConfirmDelivery(
        string eventId,
        string closed,
        string id,
        string conversationId,
        string state);
    /// <summary>Updates brain promises data for evaluate prediction.</summary>
    public abstract int UpdateEvaluatePrediction(string outcome, string evaluated, string id);
    /// <summary>Updates brain promises data for queue review.</summary>
    public abstract int UpdateQueueReview(string itemId);
    /// <summary>Updates brain promises data for queue review observation.</summary>
    public abstract int UpdateQueueReviewObservation(
        string observation,
        string now,
        string itemId);
    /// <summary>Updates brain promises data for release promise.</summary>
    public abstract int UpdateReleasePromise(
        string now,
        string id,
        string reviewEvent,
        string reconsiderEvent);
}
