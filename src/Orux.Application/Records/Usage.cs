namespace Orux.Application.Records;

internal sealed partial class ExecutionRecords
{
    /// <summary>Returns available request or response evidence for a model attempt.</summary>
    public ModelValueEvidence ModelEvidence(
        string owner,
        string run,
        string attempt,
        string direction) =>
        queries.Get<ModelEvidenceQuery, ModelValueEvidence>(
            new ModelEvidenceQuery(owner, run, attempt, direction)).Require();

    /// <summary>Checks whether the run has any model attempts.</summary>
    public bool HasAttempts(string run) =>
        queries.Get<HasAttemptsQuery, bool>(
            new HasAttemptsQuery(run)).Require();
    /// <summary>Checks whether the run has any unsettled model attempts.</summary>
    public bool HasOpenAttempt(string run) =>
        queries.Get<HasOpenAttemptQuery, bool>(
            new HasOpenAttemptQuery(run)).Require();
    /// <summary>Returns recorded model usage for a run.</summary>
    public Usage GetUsage(string owner, string run, bool inclusive = true) =>
        queries.Get<GetUsageQuery, Usage>(new(owner, run, inclusive)).Require();
    /// <summary>Reserves input and output budget for a model attempt.</summary>
    public string Reserve(string run, int inputCap, int outputCap, int? estimatedBytes = null) =>
        commands.Reserve(run, inputCap, outputCap, estimatedBytes);
    /// <summary>Settles a model attempt and records its reported usage.</summary>
    public bool Settle(
        string run,
        string attempt,
        long? input,
        long? output,
        long? cached = null,
        long? reasoning = null,
        double? elapsedMs = null,
        string? finish = null,
        bool estimatedInput = false) =>
        commands.Settle(
            run,
            attempt,
            input,
            output,
            cached,
            reasoning,
            elapsedMs,
            finish,
            estimatedInput);
}
