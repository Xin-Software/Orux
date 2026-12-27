namespace Orux.Application.Ledger;

public sealed partial class EventIngressStore
{
    /// <summary>Resolves the remote identifier of an eligible suspended run.</summary>
    public string ExternalInputTarget(string run, string revision) =>
        writer.Queries.Get<ExternalInputTargetQuery, string>(
            new ExternalInputTargetQuery(run, revision)).Require();

    /// <summary>Reads the prior outcome for a matching idempotent external decision.</summary>
    public string? ExternalDecision(string run, string key, string checkpoint, string digest) =>
        writer.Queries.Get<ExternalDecisionQuery, string?>(
            new ExternalDecisionQuery(run, key, checkpoint, digest)).Require();

    /// <summary>Claims a new external decision or returns its existing outcome.</summary>
    public (string Operation, string? Existing) ExternalDecisionIntent(
        string run,
        string key,
        string checkpoint,
        string digest) =>
        writer.Commands.Send<ExternalDecisionIntentCommand, (string, string?)>(
            new ExternalDecisionIntentCommand(run, key, checkpoint, digest)).Require();

    /// <summary>Records the decision outcome and schedules an immediate status poll.</summary>
    public void ExternalDecisionOutcome(
        string run,
        string key,
        string outcome) => _ = writer.Commands.Send<ExternalDecisionOutcomeCommand, int>(
            new ExternalDecisionOutcomeCommand(run, key, outcome)).Require();
}
