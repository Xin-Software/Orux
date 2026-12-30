using System.Text.Json;
using System.Text.Json.Serialization;
using Orux.Contracts.Projections;

namespace Orux.Contracts;

/// <summary>Lists matching working contexts and indicates if more results exist.</summary>
public sealed record SubjectPage(
    [property: JsonPropertyName("contexts")] FindSubjectsProjection[] Contexts,
    [property: JsonPropertyName("more")] bool More);

/// <summary>Counts work that reserves capacity.</summary>
public sealed record HeldWork(
    [property: JsonPropertyName("executions")] long Executions,
    [property: JsonPropertyName("stimuli")] long Stimuli,
    [property: JsonPropertyName("reviewsAtRisk")] long ReviewsAtRisk);

/// <summary>Returns a bounded slice of a tool artifact.</summary>
public sealed record ArtifactSlice(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("offset")] long Offset,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("characters")] int Characters,
    [property: JsonPropertyName("more")] bool More);

/// <summary>Pairs a prediction with its stored proposal.</summary>
public sealed record ActivePrediction(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("forecast")] JsonElement Forecast);

/// <summary>Describes a related exchange and its source.</summary>
public sealed record DialogueCue(
    int Strength,
    [property: JsonPropertyName("from")] string From,
    [property: JsonPropertyName("to")] string To,
    string Kind,
    string Origin,
    [property: JsonPropertyName("source")] string Source);

/// <summary>Reports consumption against one optional limit.</summary>
public sealed record PressureGauge(
    [property: JsonPropertyName("limit")] int? Limit,
    [property: JsonPropertyName("used")] long Used,
    [property: JsonPropertyName("remaining")] long? Remaining);

/// <summary>Identifies the last proposed tools.</summary>
public sealed record ToolProposalSummary(
    [property: JsonPropertyName("attempt")] string Attempt,
    [property: JsonPropertyName("activity")] string? Activity,
    [property: JsonPropertyName("names")] string[]? Names,
    [property: JsonPropertyName("count")] int Count);

/// <summary>Summarises remaining capacity and recent failures for an execution tree.</summary>
public sealed record ExecutionPressure(
    [property: JsonPropertyName("root")] string Root,
    [property: JsonPropertyName("attempts")] PressureGauge Attempts,
    [property: JsonPropertyName("tools")] PressureGauge Tools,
    [property: JsonPropertyName("activities")] PressureGauge Activities,
    [property: JsonPropertyName("reason")] string? Reason,
    [property: JsonPropertyName("failedActivity")] string? FailedActivity,
    [property: JsonPropertyName("refusal")] JsonElement? Refusal,
    [property: JsonPropertyName("lastFinish")] string? LastFinish,
    [property: JsonPropertyName("lastProposal")] ToolProposalSummary? LastProposal,
    [property: JsonPropertyName("lastAdmission")] string? LastAdmission);

/// <summary>Contains one visible exchange.</summary>
public sealed record FocusTurn(
    string EventId,
    string Message,
    string Reply);

/// <summary>Returns the current focus and its recent turns.</summary>
public sealed record AttentionView(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("objective")] string Objective,
    [property: JsonPropertyName("cue")] string Cue,
    [property: JsonPropertyName("turns")] FocusTurn[] Turns);

/// <summary>Describes an expectation associated with a learning episode.</summary>
public sealed record RelatedPrediction(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("prediction")] string Prediction,
    [property: JsonPropertyName("confidence")] long Confidence,
    [property: JsonPropertyName("evaluation")] string? Evaluation,
    [property: JsonPropertyName("observation")] string? Observation,
    [property: JsonPropertyName("desiredOutcome")] string? DesiredOutcome);

/// <summary>Describes one experience with its related expectations.</summary>
public sealed record LearningEpisode(
    [property: JsonPropertyName("event")] string Event,
    [property: JsonPropertyName("context")] string Context,
    [property: JsonPropertyName("run")] string Run,
    [property: JsonPropertyName("time")] string Time,
    [property: JsonPropertyName("excerpt")] string Excerpt,
    [property: JsonPropertyName("prediction")] string? Prediction,
    [property: JsonPropertyName("evaluation")] string? Evaluation,
    [property: JsonPropertyName("observation")] string? Observation,
    [property: JsonPropertyName("confidence")] long? Confidence,
    [property: JsonPropertyName("desiredOutcome")] string? DesiredOutcome,
    [property: JsonPropertyName("expectations")] List<RelatedPrediction> Expectations);

/// <summary>Reports the workflow that prompted the current event.</summary>
public sealed record CurrentWorkflow(
    [property: JsonPropertyName("runId")] string RunId,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("pending")] bool Pending);

/// <summary>Identifies a delegated execution and its state.</summary>
public sealed record DelegatedWorkflow(
    [property: JsonPropertyName("runId")] string RunId,
    [property: JsonPropertyName("state")] string State);

/// <summary>Groups pending obligations and delegated runs.</summary>
public sealed record OutstandingWork(
    [property: JsonPropertyName("promises")] List<OutstandingObligationsProjection> Promises,
    [property: JsonPropertyName("delegated")] List<DelegatedWorkflow> Delegated);

/// <summary>Describes a discovery opportunity and its most recent effort.</summary>
public sealed record Assessment(
    [property: JsonPropertyName("opportunity")] string Opportunity,
    [property: JsonPropertyName("motivation")] string Motivation,
    [property: JsonPropertyName("priority")] string Priority,
    [property: JsonPropertyName("origins")] int Origins,
    [property: JsonPropertyName("latestOrigin")] string LatestOrigin,
    [property: JsonPropertyName("decision")] string? Decision,
    [property: JsonPropertyName("lastEffort")] Effort LastEffort);

/// <summary>Measures work across the selected execution trees.</summary>
public sealed record Effort
{
    /// <summary>Gets the work complete.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool WorkComplete { get; init; }
    /// <summary>Gets the requests.</summary>
    public long Requests { get; init; }
    /// <summary>Gets the commands.</summary>
    public long Commands { get; init; }
    /// <summary>Gets the nonzero exits.</summary>
    public long NonzeroExits { get; init; }
    /// <summary>Gets the unsettled.</summary>
    public long Unsettled { get; init; }
    /// <summary>Gets the input tokens.</summary>
    public long InputTokens { get; init; }
    /// <summary>Gets the output tokens.</summary>
    public long OutputTokens { get; init; }
    /// <summary>Gets the after first failure tokens.</summary>
    public long AfterFirstFailureTokens { get; init; }
    /// <summary>Gets the review tokens.</summary>
    public long ReviewTokens { get; init; }
    /// <summary>Gets the discovery tokens.</summary>
    public long DiscoveryTokens { get; init; }
    /// <summary>Gets the elapsed seconds.</summary>
    public double ElapsedSeconds { get; init; }
    /// <summary>Gets the execution span seconds.</summary>
    public double ExecutionSpanSeconds { get; init; }
    /// <summary>Gets the stimuli.</summary>
    public long Stimuli { get; init; }
}
