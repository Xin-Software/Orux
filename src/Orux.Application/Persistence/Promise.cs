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
    string? GetEvaluationById(string id);
    /// <summary>Gets observation by identifier.</summary>
    string? GetObservationById(string id);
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
    string? ReadOfferReview(string id);
    /// <summary>Reads brain promises data for resource pressure.</summary>
    string? ReadResourcePressure();
    /// <summary>Reads brain promises data for resource pressure count.</summary>
    long ReadResourcePressureCount();
    /// <summary>Reads brain promises data for stimulus kind.</summary>
    string? ReadStimulusKind(string id);
    /// <summary>Returns related predictions for brain promises.</summary>
    List<RelatedPredictionsProjection> RelatedPredictions(string eventId);
    /// <summary>Returns responsibilities for brain promises.</summary>
    List<string> Responsibilities(string id);
    /// <summary>Gets digest by identifier.</summary>
    string? GetDigestById(string id);
}

/// <summary>Persists promise changes in the command transaction.</summary>
public interface IPromiseStore : IPromiseReader
{
    /// <summary>Loads the current state without the full proposal or evidence.</summary>
    CommitmentStatus? LoadStatus(string id);
    /// <summary>Records a delivery only if the original state still matches.</summary>
    bool Save(CommitmentDelivery delivery, string closed);
    /// <summary>Records the prediction outcome once.</summary>
    bool Evaluate(CommitmentStatus status, string outcome, string evaluated);
    /// <summary>Captures any observation and reports whether the review is new.</summary>
    bool QueueReview(string id, string? observation, string now);
    /// <summary>Release.</summary>
    bool Release(
        string now,
        string id,
        string reviewEvent,
        string reconsiderEvent);
    /// <summary>Record forecast.</summary>
    void RecordForecast(string id, string? call);
    /// <summary>Attach forecast.</summary>
    int AttachForecast(string run, string? key, string? child, string? call);
    /// <summary>Observe effect.</summary>
    bool ObserveEffect(string id, string call, string run, long code);
    /// <summary>Select forecast call.</summary>
    void SelectForecastCall(string run, string call);
    /// <summary>Record intention.</summary>
    void RecordIntention(string id, string digest);
    /// <summary>Match command.</summary>
    void MatchCommand(string call, string digest);

    /// <summary>Finds the original proposal and event for an existing promise.</summary>
    Commitment? Load(string id);
    /// <summary>Records a new promise without overwriting a concurrent proposal.</summary>
    bool Add(Commitment promise, string conversation, string? source);
}
