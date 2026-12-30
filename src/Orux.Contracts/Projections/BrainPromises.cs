using System.Text.Json.Serialization;

namespace Orux.Contracts.Projections;

/// <summary>Projects call forecasts data from brain promises.</summary>
public sealed class CallForecastsProjection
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
public sealed class PromisesProjection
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
public sealed class RelatedPredictionsProjection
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
public sealed class OutstandingObligationsProjection
{
    /// <summary>Gets the review at.</summary>
    [JsonPropertyName("reviewAt")]
    public string? ReviewAt { get; init; }
    /// <summary>Gets the focus.</summary>
    [JsonPropertyName("contextId")]
    public string? Focus { get; init; }
    /// <summary>Gets the record identifier.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = null!;
    /// <summary>Gets the objective.</summary>
    [JsonPropertyName("objective")]
    public string Objective { get; init; } = null!;
    /// <summary>Gets the kind.</summary>
    [JsonPropertyName("kind")]
    public string Kind { get; init; } = null!;
    /// <summary>Gets the thread.</summary>
    [JsonPropertyName("conversationId")]
    public string Thread { get; init; } = null!;
    /// <summary>Gets the event.</summary>
    [JsonPropertyName("sourceEventId")]
    public string Event { get; init; } = null!;
}

/// <summary>Projects queue reviews data from brain promises.</summary>
public sealed class QueueReviewsProjection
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
public sealed class ActivePredictionsProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the proposal.</summary>
    public string Proposal { get; init; } = null!;
}
