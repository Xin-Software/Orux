namespace Orux.Application.Sessions;

internal sealed partial class SessionOperations
{
    /// <summary>Creates a session with optional workspace and environment grants.</summary>
    public RunSession CreateSession(
        string owner,
        string workflow,
        string? draftVersion = null,
        string? workspaceId = null,
        string? environmentId = null) => commands.Send<CreateSessionCommand, RunSession>(
            new CreateSessionCommand(
                owner,
                workflow,
                draftVersion,
                workspaceId,
                environmentId)).Require();

    /// <summary>Lists active sessions for the owner.</summary>
    public List<RunSession> Sessions(string owner) => Sessions(owner, false);

    /// <summary>Lists sessions in the selected archive view.</summary>
    public List<RunSession> Sessions(string owner, bool archived) =>
        queries.Get<ListSessionsQuery, List<RunSession>>(
            new ListSessionsQuery(owner, archived)).Require();

    /// <summary>Gets a session owned by the caller.</summary>
    public RunSession Session(string owner, string id) =>
        queries.Get<GetSessionQuery, RunSession>(new GetSessionQuery(owner, id)).Require();

    /// <summary>Gets session details including any uncertain execution holding it.</summary>
    public RunSession SessionDetails(string owner, string id) =>
        queries.Get<SessionDetailsQuery, RunSession>(
            new SessionDetailsQuery(owner, id)).Require();

    /// <summary>Releases an uncertain execution without replaying or settling it.</summary>
    public Run ContinueSession(string owner, string session, string run) =>
        commands.Send<ContinueSessionCommand, Run>(
            new ContinueSessionCommand(owner, session, run)).Require();

    /// <summary>Updates the title or archived status of a session.</summary>
    public RunSession LabelSession(
        string owner,
        string id,
        string? title,
        bool? archived) => commands.Send<LabelCommand, RunSession>(
            new LabelCommand(owner, id, title, archived)).Require();

    /// <summary>Checks whether the run’s workflow allows the model profile.</summary>
    public bool AllowsModel(string run, string alias) =>
        queries.Get<AllowsModelQuery, bool>(
            new AllowsModelQuery(run, alias)).Require();

    internal sealed record AnsweredQuestion(string Question, string Answer);

    /// <summary>Returns recent runs and tool summaries for the session.</summary>
    public object Transcript(string owner, string id) =>
        queries.Get<TranscriptQuery, object>(
            new TranscriptQuery(owner, id)).Require();

    /// <summary>Returns the owner’s configured default workflow, if any.</summary>
    public string? Default(string owner) =>
        queries.Get<DefaultQuery, string?>(
            new DefaultQuery(owner)).Require();

    /// <summary>Sets or clears the owner’s default workflow.</summary>
    public string? SetDefault(string owner, string? workflow) =>
        commands.Send<SetDefaultCommand, string?>(
            new SetDefaultCommand(owner, workflow)).Require();

    internal sealed record AgentCheckpoint(string Binding, string Value);

    /// <summary>Reads the activity checkpoint for the selected model.</summary>
    public string? Checkpoint(string run, string activity, string binding) =>
        queries.Get<CheckpointQuery, string?>(
            new CheckpointQuery(run, activity, binding)).Require();

    /// <summary>Stages a checkpoint in the current session context.</summary>
    public void StageCheckpoint(string run, string activity, string binding, string value) =>
        _ = commands.Send<StageCheckpointCommand, int>(
            new StageCheckpointCommand(run, activity, binding, value)).Require();
}
