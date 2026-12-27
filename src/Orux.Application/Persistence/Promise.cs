namespace Orux.Application.Persistence;

/// <summary>Reads promise projections.</summary>
public interface IPromiseReader
{
    /// <summary>Returns active predictions for brain promises.</summary>
    List<ActivePredictionsProjection> ActivePredictions(
        string eventId,
        string conversationId,
        string? subject);
    /// <summary>Returns call forecasts for brain promises.</summary>
    List<CallForecastsProjection> CallForecasts(string run, string call);
    /// <summary>Gets evaluation by identifier.</summary>
    object? GetEvaluationById(string id);
    /// <summary>Gets observation by identifier.</summary>
    object? GetObservationById(string id);
    /// <summary>Returns outstanding obligations for brain promises.</summary>
    List<OutstandingObligationsProjection> OutstandingObligations(
        string? thread,
        int limit);
    /// <summary>Returns promises for brain promises.</summary>
    List<PromisesProjection> Promises(
        string reviewPrefix,
        string? id,
        long offset,
        string reconsiderPrefix,
        int limit);
    /// <summary>Returns queue reviews for brain promises.</summary>
    List<QueueReviewsProjection> QueueReviews(string now, string reviewPrefix);
    /// <summary>Reads brain promises data for offer review.</summary>
    object? ReadOfferReview(string id);
    /// <summary>Reads brain promises data for resource pressure.</summary>
    object? ReadResourcePressure();
    /// <summary>Reads brain promises data for resource pressure count.</summary>
    long ReadResourcePressureCount();
    /// <summary>Reads brain promises data for stimulus kind.</summary>
    object? ReadStimulusKind(string id);
    /// <summary>Returns related predictions for brain promises.</summary>
    List<RelatedPredictionsProjection> RelatedPredictions(string eventId);
    /// <summary>Returns responsibilities for brain promises.</summary>
    List<string> Responsibilities(string id);
    /// <summary>Gets digest by identifier.</summary>
    object? GetDigestById(string id);
}

/// <summary>Persists promise changes in the command transaction.</summary>
public interface IPromiseStore : IPromiseReader
{
    /// <summary>Updates brain promises data for confirm delivery.</summary>
    int UpdateConfirmDelivery(
        string eventId,
        string closed,
        string id,
        string conversationId,
        string state);
    /// <summary>Updates brain promises data for evaluate prediction.</summary>
    int UpdateEvaluatePrediction(string outcome, string evaluated, string id);
    /// <summary>Updates brain promises data for queue review.</summary>
    int UpdateQueueReview(string itemId);
    /// <summary>Updates brain promises data for queue review observation.</summary>
    int UpdateQueueReviewObservation(
        string observation,
        string now,
        string itemId);
    /// <summary>Updates brain promises data for release promise.</summary>
    int UpdateReleasePromise(
        string now,
        string id,
        string reviewEvent,
        string reconsiderEvent);
    /// <summary>Inserts forecast links data for forecast.</summary>
    int InsertForecast(string id, string? call);
    /// <summary>Updates forecast links data for bind forecast.</summary>
    int UpdateBindForecast(string run, string? key, string? child, string? call);
    /// <summary>Updates forecast links data for observe effect.</summary>
    int UpdateObserveEffect(string id, string call, string run, long code);
    /// <summary>Updates forecast links data for select forecast call.</summary>
    int UpdateSelectForecastCall(string run, string call);
    /// <summary>Inserts forecast intentions data for record intention.</summary>
    int InsertRecordIntention(string id, string digest);
    /// <summary>Requests the update begin operation.</summary>
    int UpdateBeginCommand(string call, string digest);

    /// <summary>Finds the original proposal and event for an existing promise.</summary>
    Commitment? Load(string id);
    /// <summary>Records a new promise without overwriting a concurrent proposal.</summary>
    bool Add(Commitment promise, string conversation, string? source);
}
