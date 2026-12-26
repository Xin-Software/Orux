using static Orux.Persistence.Sqlite.SqliteSessions;
using Orux.Application;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteSessions
{
    /// <summary>Creates a session with optional workspace and environment grants.</summary>
    public RunSession CreateSession(
        string owner,
        string workflow,
        string? draftVersion = null,
        string? workspaceId = null,
        string? environmentId = null) => writer.Commands.Send<CreateSessionCommand, RunSession>(
            new CreateSessionCommand(
                owner,
                workflow,
                draftVersion,
                workspaceId,
                environmentId)).Value;

    internal RunSession NewSession(
        string owner,
        string workflow,
        string? draftVersion,
        string? workspaceId,
        string? environmentId) =>
        writer.Session.Create(owner, workflow, draftVersion, workspaceId, environmentId);

    /// <summary>Lists active sessions for the owner.</summary>
    public List<RunSession> Sessions(string owner) => Sessions(owner, false);

    /// <summary>Lists sessions in the selected archive view.</summary>
    public List<RunSession> Sessions(string owner, bool archived) =>
        writer.Session.List(owner, archived);

    /// <summary>Gets a session owned by the caller.</summary>
    public RunSession Session(string owner, string id) => writer.Session.Get(owner, id);

    /// <summary>Gets session details including any uncertain execution holding it.</summary>
    public RunSession SessionDetails(string owner, string id) =>
        writer.Queries.Get<SessionDetailsQuery, RunSession>(
            new SessionDetailsQuery(owner, id)).Value;

    internal string? BlockingRun(string owner, string session) =>
        writer.Session.Checkouts.ReadBlockingRun(owner, session) as string;

    /// <summary>Releases an uncertain execution without replaying or settling it.</summary>
    public Run ContinueSession(string owner, string session, string run) =>
        writer.Commands.Send<ContinueSessionCommand, Run>(
            new ContinueSessionCommand(owner, session, run)).Value;

    internal Run ReleaseBlocker(string owner, string session, string run)
    {
        if (BlockingRun(owner, session) != run)
            throw new ApiError(409, "session_blocker_changed");
        if (Tools.CheckoutTree(run).Any(
            member => member.Busy || !IsTerminal(member.State) || Active.HasOperation(member.Id)))
            throw new ApiError(409, "execution_still_active");
        Tools.ReleaseCheckout(run);
        RetireContexts(run);
        return Runs.Get(owner, run);
    }

    /// <summary>Updates the title or archived status of a session.</summary>
    public RunSession LabelSession(
        string owner,
        string id,
        string? title,
        bool? archived) => writer.Session.Label(owner, id, title, archived);

    /// <summary>Checks whether the run’s workflow allows the model profile.</summary>
    public bool AllowsModel(string run, string alias) =>
        writer.Queries.Get<AllowsModelQuery, bool>(
            new AllowsModelQuery(run, alias)).Value;

    internal sealed record AnsweredQuestion(string Question, string Answer);

    internal List<AnsweredQuestion> Answered(string run) =>
        writer.Execution.BlockQuestions.Answered(run)
            .Select(r => new AnsweredQuestion(r.Description, r.Answer)).ToList();

    /// <summary>Returns recent runs and tool summaries for the session.</summary>
    public object Transcript(string owner, string id) =>
        writer.Queries.Get<TranscriptQuery, object>(
            new TranscriptQuery(owner, id)).Value;

    /// <summary>Returns the owner’s configured default workflow, if any.</summary>
    public string? Default(string owner) =>
        writer.Queries.Get<DefaultQuery, string?>(
            new DefaultQuery(owner)).Value;

    /// <summary>Sets or clears the owner’s default workflow.</summary>
    public string? SetDefault(string owner, string? workflow) =>
        writer.Commands.Send<SetDefaultCommand, string?>(
            new SetDefaultCommand(owner, workflow)).Value;

    internal sealed record AgentCheckpoint(string Binding, string Value);

    internal string CheckpointKey(string run, string activity) =>
        JsonSerializer.Serialize(
            new[]
    {
                "agent",
                writer.Execution.Runs.GetWorkflowById(run),
                Blocks.BlockVersion(run),
                activity,
    });

    /// <summary>Reads the activity checkpoint for the selected model.</summary>
    public string? Checkpoint(string run, string activity, string binding) =>
        writer.Queries.Get<CheckpointQuery, string?>(
            new CheckpointQuery(run, activity, binding)).Value;

    /// <summary>Stages a checkpoint in the current session context.</summary>
    public void StageCheckpoint(string run, string activity, string binding, string value) =>
        _ = writer.Commands.Send<StageCheckpointCommand, int>(
            new StageCheckpointCommand(run, activity, binding, value)).Value;
}

internal sealed record CreateSessionCommand(
    string Owner,
    string Workflow,
    string? DraftVersion,
    string? WorkspaceId,
    string? EnvironmentId)
    : ICommand<RunSession>;

internal sealed class CreateSessionHandler(SqliteSessions ledger)
    : CommandHandler<CreateSessionCommand, RunSession>
{
    /// <inheritdoc />
    protected override RunSession Execute(CreateSessionCommand message)
    {
        return ledger.NewSession(
            message.Owner,
            message.Workflow,
            message.DraftVersion,
            message.WorkspaceId,
            message.EnvironmentId);
    }
}

internal sealed record SessionDetailsQuery(string Owner, string Id)
    : IQuery<RunSession>;

internal sealed class SessionDetailsHandler(
    SqliteWriteContext writer,
    SqliteSessions ledger)
    : QueryHandler<SessionDetailsQuery, RunSession>
{
    /// <inheritdoc />
    protected override RunSession Execute(SessionDetailsQuery message)
    {
        lock (writer.Sync)
            return ledger.Session(
                message.Owner,
                message.Id) with
            { BlockingRunId = ledger.BlockingRun(message.Owner, message.Id) };
    }
}

internal sealed record ContinueSessionCommand(
    string Owner,
    string Session,
    string Run)
    : ICommand<Run>;

internal sealed class ContinueSessionHandler(SqliteSessions ledger)
    : CommandHandler<ContinueSessionCommand, Run>
{
    /// <inheritdoc />
    protected override Run Execute(ContinueSessionCommand message)
    {
        return ledger.ReleaseBlocker(message.Owner, message.Session, message.Run);
    }
}

internal sealed record AllowsModelQuery(string Run, string Alias)
    : IQuery<bool>;

internal sealed class AllowsModelHandler(
    SqliteWriteContext writer,
    Catalog Catalog)
    : QueryHandler<AllowsModelQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(AllowsModelQuery message)
    {
        lock (writer.Sync)
            return writer.Execution.Runs.GetWorkflowById(message.Run) is string workflow &&
                Catalog.Models.Any(p => p.Id == message.Alias && p.Workflows.Contains(workflow));
    }
}

internal sealed record TranscriptQuery(string Owner, string Id)
    : IQuery<object>;

internal sealed class TranscriptHandler(
    SqliteWriteContext writer,
    SqliteSessions ledger)
    : QueryHandler<TranscriptQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(TranscriptQuery message)
    {
        lock (writer.Sync)
        {
            ledger.Session(message.Owner, message.Id);
            return writer.Dispatch.LocalCalls.Transcript(
                message.Id,
                message.Owner,
                BuiltInTools.Shell).Select(r =>
{
    JsonElement? result = ReadResult(r.Result);
    return new
    {
        runId = r.Id,
        memoryRevision = r.Revision is null ? 0 : r.Revision.Value,
        prompt = r.Prompt,
        hasTypedResult = result.HasValue,
        result,
        state = r.State,
        activity = JsonSerializer.Deserialize<string[]>(r.Tools),
        resultOmitted = r.Omitted,
        shellCalls = JsonSerializer.Deserialize<JsonElement>(r.Invocations),
        reason = r.Reason,
        questions = ledger.Answered(r.Id),
    };
}).ToList();
        }
    }
}

internal sealed record DefaultQuery(string Owner)
    : IQuery<string?>;

internal sealed class DefaultHandler(SqliteWriteContext writer)
    : QueryHandler<DefaultQuery, string?>
{
    /// <inheritdoc />
    protected override string? Execute(DefaultQuery message)
    {
        string owner = message.Owner;
        lock (writer.Sync)
            return writer.Session.Preferences.GetWorkflowByOwner(owner) as string;
    }
}

internal sealed record SetDefaultCommand(string Owner, string? Workflow)
    : ICommand<string?>;

internal sealed class SetDefaultHandler(
    Catalog Catalog,
    SqliteWriteContext writer)
    : CommandHandler<SetDefaultCommand, string?>
{
    /// <inheritdoc />
    protected override string? Execute(SetDefaultCommand message)
    {
        string? workflow = message.Workflow;
        if (workflow != null)
            Catalog.Version(workflow);
        writer.Session.Preferences.InsertSetDefault(message.Owner, workflow);
        return workflow;
    }
}

internal sealed record CheckpointQuery(
    string Run,
    string Activity,
    string Binding)
    : IQuery<string?>;

internal sealed class CheckpointHandler(
    SqliteWriteContext writer,
    SqliteSessions ledger)
    : QueryHandler<CheckpointQuery, string?>
{
    /// <inheritdoc />
    protected override string? Execute(CheckpointQuery message)
    {
        lock (writer.Sync)
        {
            if (ledger.ReadContext(
                ledger.ContextId(message.Run),
                ledger.CheckpointKey(message.Run, message.Activity)) is not { } value)
                return null;
            AgentCheckpoint checkpoint = JsonSerializer.Deserialize<AgentCheckpoint>(value)!;
            if (checkpoint.Binding != message.Binding)
                throw new InvalidDataException("model_profile_changed");
            return checkpoint.Value;
        }
    }
}

internal sealed record StageCheckpointCommand(
    string Run,
    string Activity,
    string Binding,
    string Value)
    : ICommand<int>;

internal sealed class StageCheckpointHandler(
    SqliteWriteContext writer,
    SqliteSessions ledger)
    : CommandHandler<StageCheckpointCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(StageCheckpointCommand message)
    {
        string run = message.Run;
        if (
            writer.Context.Contexts.ReadStageCheckpoint(run) == null
    )
            return 0;
        ledger.Checkpoint(run, message.Activity, message.Binding);
        string serialized = JsonSerializer.Serialize(
            new AgentCheckpoint(message.Binding, message.Value));
        Capacity.Check(
            "checkpoint",
            System.Text.Encoding.UTF8.GetByteCount(message.Value),
            Capacity.Current.ContextBytes);
        ledger.WriteContext(
            ledger.ContextId(run),
            ledger.CheckpointKey(run, message.Activity),
            "checkpoint",
            serialized);
        return 1;
    }
}
