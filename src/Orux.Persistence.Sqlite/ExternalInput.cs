using Orux.Application;
using Orux.Core;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EventIngressStore
{
    /// <summary>Resolves the remote identifier of an eligible suspended run.</summary>
    public string ExternalInputTarget(string run, string revision) =>
        writer.Queries.Get<ExternalInputTargetQuery, string>(
            new ExternalInputTargetQuery(run, revision)).Value;

    /// <summary>Reads the prior outcome for a matching idempotent external decision.</summary>
    public string? ExternalDecision(string run, string key, string checkpoint, string digest) =>
        writer.Queries.Get<ExternalDecisionQuery, string?>(
            new ExternalDecisionQuery(run, key, checkpoint, digest)).Value;

    /// <summary>Claims a new external decision or returns its existing outcome.</summary>
    public (string Operation, string? Existing) ExternalDecisionIntent(
        string run,
        string key,
        string checkpoint,
        string digest) =>
        writer.Commands.Send<ExternalDecisionIntentCommand, (string, string?)>(
            new ExternalDecisionIntentCommand(run, key, checkpoint, digest)).Value;

    /// <summary>Records the decision outcome and schedules an immediate status poll.</summary>
    public void ExternalDecisionOutcome(
        string run,
        string key,
        string outcome) => _ = writer.Commands.Send<ExternalDecisionOutcomeCommand, int>(
            new ExternalDecisionOutcomeCommand(run, key, outcome)).Value;
}

internal sealed record ExternalInputTargetQuery(
    string Run,
    string Revision)
    : IQuery<string>;

internal sealed class ExternalInputTargetHandler(
    SqliteWriteContext writer)
    : QueryHandler<ExternalInputTargetQuery, string>
{
    /// <inheritdoc />
    protected override string Execute(ExternalInputTargetQuery message)
    {
        lock (writer.Sync)
            return writer.Dispatch.External.ReadExternalInputTarget(
                message.Run,
                message.Revision) as string
                ?? throw new ApiError(409, "external_input_unavailable");
    }
}

internal sealed record ExternalDecisionQuery(
    string Run,
    string Key,
    string Checkpoint,
    string Digest)
    : IQuery<string?>;

internal sealed class ExternalDecisionHandler(SqliteWriteContext writer)
    : QueryHandler<ExternalDecisionQuery, string?>
{
    /// <inheritdoc />
    protected override string? Execute(ExternalDecisionQuery message)
    {
        lock (writer.Sync)
        {
            (string Checkpoint, string Digest, string Outcome) existing =
                writer.Dispatch.ExternalDecisions.ExternalDecision(message.Run, message.Key)
                    .Select(r => (Checkpoint: r.Checkpoint, Digest: r.Digest, Outcome: r.Outcome))
                        .SingleOrDefault();
            if (existing.Outcome != null
                && (existing.Checkpoint != message.Checkpoint || existing.Digest != message.Digest))
                throw new ApiError(409, "idempotency_conflict");
            return existing.Outcome;
        }
    }
}

internal sealed record ExternalDecisionIntentCommand(
    string Run,
    string Key,
    string Checkpoint,
    string Digest)
    : ICommand<(string, string?)>;

internal sealed class ExternalDecisionIntentHandler(
    SqliteWriteContext writer,
    EventIngressStore ledger)
    : CommandHandler<ExternalDecisionIntentCommand, (string, string?)>
{
    /// <inheritdoc />
    protected override (string, string?) Execute(ExternalDecisionIntentCommand message)
    {
        string run = message.Run;
        string? existing = ledger.ExternalDecision(
            run,
            message.Key,
            message.Checkpoint,
            message.Digest);
        if (existing != null)
            return ("", existing);
        string operation = Guid.NewGuid().ToString("N");
        if (Convert.ToInt64(
            writer.Dispatch.ExternalDecisions.CountRun(run)) >= 16)
            throw new ApiError(429, "external_input_capacity");
        if (writer.Dispatch.ExternalDecisions.InsertExternalDecisionIntent(
                run,
                message.Key,
                message.Checkpoint,
                message.Digest,
                operation) != 1)
            throw new ApiError(409, "checkpoint_claimed");
        writer.Changed(run);
        return (operation, null);
    }
}

internal sealed record ExternalDecisionOutcomeCommand(
    string Run,
    string Key,
    string Outcome)
    : ICommand<int>;

internal sealed class ExternalDecisionOutcomeHandler(
    SqliteWriteContext writer)
    : CommandHandler<ExternalDecisionOutcomeCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ExternalDecisionOutcomeCommand message)
    {
        string run = message.Run;
        writer.Dispatch.ExternalDecisions.UpdateExternalDecisionOutcome(
            run,
            message.Key,
            message.Outcome);
        writer.Dispatch.External.UpdateExternalDecisionOutcome(run, Now());
        writer.Changed(run);
        return 0;
    }
}
