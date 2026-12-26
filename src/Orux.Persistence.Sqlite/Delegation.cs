using Orux.Application;
using Orux.Core;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EventIngressStore
{
    /// <summary>Records a changed checkpoint for a delegated run.</summary>
    public void ObserveCheckpoint(string run, string? checkpoint) =>
        _ = writer.Commands.Send<ObserveCheckpointCommand, int>(
            new ObserveCheckpointCommand(run, checkpoint)).Value;

    /// <summary>Gets the external operation status visible to the run owner.</summary>
    public object ExternalStatus(string owner, string run) =>
        writer.Queries.Get<ExternalStatusQuery, object>(
            new ExternalStatusQuery(owner, run)).Value;

    /// <summary>Records an external operation intent and returns its unique key.</summary>
    public string CreateExternalIntent(string run, string revision) =>
        writer.Commands.Send<CreateExternalIntentCommand, string>(
            new CreateExternalIntentCommand(run, revision)).Value;

    /// <summary>Returns whether the run has a recorded external operation intent.</summary>
    public bool HasExternalIntent(string run) =>
        writer.Queries.Get<HasExternalIntentQuery, bool>(
            new HasExternalIntentQuery(run)).Value;

    /// <summary>Records the external operation identifier returned on acceptance.</summary>
    public void ExternalAccepted(string run, string id) =>
        _ = writer.Commands.Send<ExternalAcceptedCommand, int>(
            new ExternalAcceptedCommand(run, id)).Value;

    /// <summary>Claims the next external operation due for a status poll.</summary>
    public (Run Run, string Id, string Revision)? DueExternal() =>
        writer.Commands.Send<DueExternalCommand, (Run, string, string)?>(
            new DueExternalCommand()).Value;

    /// <summary>Records external cancellation and starts cancelling a suspended run.</summary>
    public void ExternalCancelled(string run) =>
        _ = writer.Commands.Send<ExternalCancelledCommand, int>(
            new ExternalCancelledCommand(run)).Value;

    /// <summary>Resolves the run cancellation outcome from remote evidence.</summary>
    public string CancellationOutcome(string run) =>
        writer.Queries.Get<CancellationOutcomeQuery, string>(
            new CancellationOutcomeQuery(run)).Value;

    /// <summary>Records an external failure and starts cancelling a suspended run.</summary>
    public void ExternalFailed(string run) => _ = writer.Commands.Send<ExternalFailedCommand, int>(
            new ExternalFailedCommand(run)).Value;

    /// <summary>Returns whether a remote failure is recorded for the run.</summary>
    public bool KnownRemoteFailure(string run) =>
        writer.Queries.Get<KnownRemoteFailureQuery, bool>(
            new KnownRemoteFailureQuery(run)).Value;

    /// <summary>Persists a delegated result and marks a suspended run ready to resume.</summary>
    public void ExternalReady(string run, string value) =>
        _ = writer.Commands.Send<ExternalReadyCommand, int>(
            new ExternalReadyCommand(run, value)).Value;

    /// <summary>Returns whether the run has a persisted delegated result.</summary>
    public bool HasDelegatedResult(string run) =>
        writer.Queries.Get<HasDelegatedResultQuery, bool>(
            new HasDelegatedResultQuery(run)).Value;

    /// <summary>Reads the persisted delegated result for the run.</summary>
    public string DelegatedResult(string run) =>
        writer.Queries.Get<DelegatedResultQuery, string>(
            new DelegatedResultQuery(run)).Value;
}

internal sealed record ObserveCheckpointCommand(
    string Run,
    string? Checkpoint)
    : ICommand<int>;

internal sealed class ObserveCheckpointHandler(SqliteWriteContext writer)
    : CommandHandler<ObserveCheckpointCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ObserveCheckpointCommand message)
    {
        string run = message.Run;
        string? prior = writer.Execution.Runs.GetCheckpointByRun(run) as string;
        if (prior == message.Checkpoint)
            return 0;

        writer.Execution.Runs.SetRemoteCheckpoint(run, message.Checkpoint);
        writer.Changed(run);
        return 0;
    }
}

internal sealed record ExternalStatusQuery(string Owner, string Run)
    : IQuery<object>;

internal sealed class ExternalStatusHandler(
    SqliteWriteContext writer,
    EventIngressStore ledger)
    : QueryHandler<ExternalStatusQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(ExternalStatusQuery message)
    {
        lock (writer.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return writer.Dispatch.External.ExternalStatus(message.Run).Select(r => (object)new
            {
                externalId = r.Remote,
                contractRevision = r.Revision,
                polls = r.Polls,
                humanOnlyCheckpoint = r.Checkpoint,
                historyComplete = false
            }).SingleOrDefault() ?? throw new ApiError(404, "unknown_external_operation");
        }
    }
}

internal sealed record CreateExternalIntentCommand(
    string Run,
    string Revision)
    : ICommand<string>;

internal sealed class CreateExternalIntentHandler(
    SqliteWriteContext writer)
    : CommandHandler<CreateExternalIntentCommand, string>
{
    /// <inheritdoc />
    protected override string Execute(CreateExternalIntentCommand message)
    {
        string key = Guid.NewGuid().ToString("N");
        if (writer.Dispatch.External.InsertCreateExternalIntent(
            message.Run,
            key,
            message.Revision,
            Now()) != 1)
            throw new InvalidOperationException("ambiguous_external_create");

        writer.Changed(message.Run);
        return key;
    }
}

internal sealed record HasExternalIntentQuery(string Run)
    : IQuery<bool>;

internal sealed class HasExternalIntentHandler(SqliteWriteContext writer)
    : QueryHandler<HasExternalIntentQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(HasExternalIntentQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
            return writer.Dispatch.External.GetKeyByRun(run) != null;
    }
}

internal sealed record ExternalAcceptedCommand(string Run, string Id)
    : ICommand<int>;

internal sealed class ExternalAcceptedHandler(SqliteWriteContext writer)
    : CommandHandler<ExternalAcceptedCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ExternalAcceptedCommand message)
    {
        writer.Dispatch.External.UpdateExternalAccepted(message.Run, message.Id);
        writer.Changed(message.Run);
        return 0;
    }
}

internal sealed record DueExternalCommand()
    : ICommand<(Run, string, string)?>;

internal sealed class DueExternalHandler(
    SqliteWriteContext writer,
    EventIngressStore ledger)
    : CommandHandler<DueExternalCommand, (Run, string, string)?>
{
    /// <inheritdoc />
    protected override (Run, string, string)? Execute(DueExternalCommand message)
    {
        (Run Run, string Id, string Revision, int Polls) work =
            writer.Execution.Runs.DueExternal(Now()).Select(r => (
                Run: ReadRun(r),
                Id: r.ExternalId,
                Revision: r.ExternalRevision,
                Polls: r.ExternalPolls
)).SingleOrDefault();

        if (work.Run == null)
            return null;

        if (work.Polls >= 120
            || DateTimeOffset.Parse(work.Run.CreatedAt)
                < DateTimeOffset.UtcNow.AddHours(-1))
        {
            ledger.Runs.Change(work.Run.RunId, "uncertain");
            return null;
        }

        double delay = Math.Min(30, 1 + work.Polls) + Random.Shared.NextDouble();
        writer.Dispatch.External.UpdateDueExternal(
            work.Run.RunId,
            DateTimeOffset.UtcNow.AddSeconds(delay).ToString("O"));
        return (work.Run, work.Id, work.Revision);
    }
}

internal sealed record ExternalCancelledCommand(string Run)
    : ICommand<int>;

internal sealed class ExternalCancelledHandler(
    SqliteWriteContext writer,
    EventIngressStore ledger)
    : CommandHandler<ExternalCancelledCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ExternalCancelledCommand message)
    {
        string run = message.Run;
        if (writer.Execution.Runs.GetStateById(run) as string != "suspended")
            return 0;

        writer.Execution.Runs.MarkRemoteCancelled(run);
        writer.Changed(run);
        ledger.Runs.Change(run, "cancelling");
        return 0;
    }
}

internal sealed record CancellationOutcomeQuery(string Run)
    : IQuery<string>;

internal sealed class CancellationOutcomeHandler(
    SqliteWriteContext writer,
    EventIngressStore ledger)
    : QueryHandler<CancellationOutcomeQuery, string>
{
    /// <inheritdoc />
    protected override string Execute(CancellationOutcomeQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
        {
            if (ledger.KnownRemoteFailure(run))
                return "failed";

            if (writer.Execution.Runs.HasRemoteCancellations(run) != null)
                return "cancelled";

            return ledger.Runs.Ambiguous(run) ? "uncertain" : "cancelled";
        }
    }
}

internal sealed record ExternalFailedCommand(string Run)
    : ICommand<int>;

internal sealed class ExternalFailedHandler(
    SqliteWriteContext writer,
    EventIngressStore ledger)
    : CommandHandler<ExternalFailedCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ExternalFailedCommand message)
    {
        string run = message.Run;
        if (writer.Execution.Runs.GetStateById(run) as string != "suspended")
            return 0;

        writer.Execution.Runs.MarkExternalFailure(run);
        ledger.Runs.Change(run, "cancelling");
        return 0;
    }
}

internal sealed record KnownRemoteFailureQuery(string Run)
    : IQuery<bool>;

internal sealed class KnownRemoteFailureHandler(SqliteWriteContext writer)
    : QueryHandler<KnownRemoteFailureQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(KnownRemoteFailureQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
            return writer.Execution.Runs.HasExternalFailures(run) != null;
    }
}

internal sealed record ExternalReadyCommand(string Run, string Value)
    : ICommand<int>;

internal sealed class ExternalReadyHandler(
    SqliteWriteContext writer,
    EventIngressStore ledger)
    : CommandHandler<ExternalReadyCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ExternalReadyCommand message)
    {
        string run = message.Run;
        if (writer.Execution.Runs.GetStateById(run) as string != "suspended")
            return 0;

        writer.Dispatch.External.UpdateExternalReady(run, message.Value);
        ledger.Runs.Change(run, "resuming");
        return 0;
    }
}

internal sealed record HasDelegatedResultQuery(string Run)
    : IQuery<bool>;

internal sealed class HasDelegatedResultHandler(SqliteWriteContext writer)
    : QueryHandler<HasDelegatedResultQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(HasDelegatedResultQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
            return writer.Dispatch.External.GetValueByRun(run) is string;
    }
}

internal sealed record DelegatedResultQuery(string Run)
    : IQuery<string>;

internal sealed class DelegatedResultHandler(SqliteWriteContext writer)
    : QueryHandler<DelegatedResultQuery, string>
{
    /// <inheritdoc />
    protected override string Execute(DelegatedResultQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
            return writer.Dispatch.External.GetValueByRun(run) as string
                ?? throw new InvalidOperationException("missing_external_result");
    }
}
