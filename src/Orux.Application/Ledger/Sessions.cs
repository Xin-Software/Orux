using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

public sealed partial class LedgerSessions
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
                environmentId)).Require();

    internal RunSession NewSession(
        string owner,
        string workflow,
        string? draftVersion,
        string? workspaceId,
        string? environmentId)
    {
        if (workflow.Length > 0 && draftVersion == null)
            Catalog.Version(workflow);
        if (!Domain.Session.HasCapacity(writer.Session.Count()))
            throw new ApiError(429, "session_capacity");
        string id = Guid.NewGuid().ToString("N");
        string? environmentRevision = null;
        string? workspaceRevision = null;
        if (environmentId != null)
        {
            Resource resource =
                Catalog
                    .Discover(owner)
                    .SingleOrDefault(r => r.Type == "environment" && r.Id == environmentId)
                ?? throw new ApiError(403, "environment_unavailable");
            if (
                resource.Capabilities is not EnvironmentPolicy policy
                || workspaceId != null && workspaceId != policy.Workspace
            )
                throw new ApiError(422, "environment_workspace_mismatch");
            workspaceId = policy.Workspace;
            environmentRevision = resource.Revision;
        }
        if (workspaceId != null)
        {
            Resource workspace = Catalog.Discover(owner)
                .SingleOrDefault(r => r.Type == "workspace" && r.Id == workspaceId)
                ?? throw new ApiError(403, "workspace_unavailable");
            workspaceRevision = workspace.Revision;
        }
        writer.Session.Add(
            new NewSession(
                id,
                owner,
                workflow,
                draftVersion,
                workspaceId,
                workspaceRevision,
                environmentId,
                environmentRevision));
        return Session(owner, id);
    }

    /// <summary>Lists active sessions for the owner.</summary>
    public List<RunSession> Sessions(string owner) => Sessions(owner, false);

    /// <summary>Lists sessions in the selected archive view.</summary>
    public List<RunSession> Sessions(string owner, bool archived) =>
        writer.Queries.Get<ListSessionsQuery, List<RunSession>>(
            new ListSessionsQuery(owner, archived)).Require();

    /// <summary>Gets a session owned by the caller.</summary>
    public RunSession Session(string owner, string id) =>
        writer.Queries.Get<GetSessionQuery, RunSession>(new GetSessionQuery(owner, id)).Require();

    /// <summary>Gets session details including any uncertain execution holding it.</summary>
    public RunSession SessionDetails(string owner, string id) =>
        writer.Queries.Get<SessionDetailsQuery, RunSession>(
            new SessionDetailsQuery(owner, id)).Require();

    internal string? BlockingRun(string owner, string session) =>
        writer.Session.ReadBlockingRun(owner, session);

    /// <summary>Releases an uncertain execution without replaying or settling it.</summary>
    public Run ContinueSession(string owner, string session, string run) =>
        writer.Commands.Send<ContinueSessionCommand, Run>(
            new ContinueSessionCommand(owner, session, run)).Require();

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
        bool? archived) => writer.Commands.Send<LabelCommand, RunSession>(
            new LabelCommand(owner, id, title, archived)).Require();

    /// <summary>Checks whether the run’s workflow allows the model profile.</summary>
    public bool AllowsModel(string run, string alias) =>
        writer.Queries.Get<AllowsModelQuery, bool>(
            new AllowsModelQuery(run, alias)).Require();

    internal sealed record AnsweredQuestion(string Question, string Answer);

    internal List<AnsweredQuestion> Answered(string run) =>
        writer.Execution.Answered(run)
            .Select(r => new AnsweredQuestion(r.Description, r.Answer)).ToList();

    /// <summary>Returns recent runs and tool summaries for the session.</summary>
    public object Transcript(string owner, string id) =>
        writer.Queries.Get<TranscriptQuery, object>(
            new TranscriptQuery(owner, id)).Require();

    /// <summary>Returns the owner’s configured default workflow, if any.</summary>
    public string? Default(string owner) =>
        writer.Queries.Get<DefaultQuery, string?>(
            new DefaultQuery(owner)).Require();

    /// <summary>Sets or clears the owner’s default workflow.</summary>
    public string? SetDefault(string owner, string? workflow) =>
        writer.Commands.Send<SetDefaultCommand, string?>(
            new SetDefaultCommand(owner, workflow)).Require();

    internal sealed record AgentCheckpoint(string Binding, string Value);

    string ISessionsProjection.CheckpointKey(string run, string activity) =>
        JsonSerializer.Serialize(
            new[]
    {
                "agent",
                writer.Execution.GetWorkflowById(run),
                writer.Execution.GetVersionById(run)!,
                activity,
    });

    /// <summary>Reads the activity checkpoint for the selected model.</summary>
    public string? Checkpoint(string run, string activity, string binding) =>
        writer.Queries.Get<CheckpointQuery, string?>(
            new CheckpointQuery(run, activity, binding)).Require();

    /// <summary>Stages a checkpoint in the current session context.</summary>
    public void StageCheckpoint(string run, string activity, string binding, string value) =>
        _ = writer.Commands.Send<StageCheckpointCommand, int>(
            new StageCheckpointCommand(run, activity, binding, value)).Require();

    List<AnsweredQuestion> ISessionsProjection.Answered(string run) =>
        Answered(run);
}
