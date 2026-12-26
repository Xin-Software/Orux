using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SessionCommands
{
    /// <summary>Creates a session with optional workspace and environment grants.</summary>
    public RunSession CreateSession(
        string owner,
        string workflow,
        string? draftVersion = null,
        string? workspaceId = null,
        string? environmentId = null) => writer.Write(() =>
             NewSession(owner, workflow, draftVersion, workspaceId, environmentId));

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
    public RunSession SessionDetails(string owner, string id)
    {
        lock (writer.Sync)
            return Session(owner, id) with { BlockingRunId = BlockingRun(owner, id) };
    }

    internal string? BlockingRun(string owner, string session) =>
        writer.Session.Checkouts.ReadBlockingRun(owner, session) as string;

    /// <summary>Releases an uncertain execution without replaying or settling it.</summary>
    public Run ContinueSession(string owner, string session, string run) => writer.Write(
        () => ReleaseBlocker(owner, session, run));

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
    public bool AllowsModel(string run, string alias)
    {
        lock (writer.Sync)
            return writer.Execution.Runs.GetWorkflowById(run) is string workflow &&
                Catalog.Models.Any(p => p.Id == alias && p.Workflows.Contains(workflow));
    }

    private sealed record AnsweredQuestion(string Question, string Answer);

    private List<AnsweredQuestion> Answered(string run) =>
        writer.Execution.BlockQuestions.Answered(run)
            .Select(r => new AnsweredQuestion(r.Description, r.Answer)).ToList();

    /// <summary>Returns recent runs and tool summaries for the session.</summary>
    public object Transcript(string owner, string id)
    {
        lock (writer.Sync)
        {
            Session(owner, id);
            return writer.Dispatch.LocalCalls.Transcript(id, owner, BuiltInTools.Shell).Select(r =>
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
        questions = Answered(r.Id),
    };
}).ToList();
        }
    }

    /// <summary>Returns the owner’s configured default workflow, if any.</summary>
    public string? Default(string owner)
    {
        lock (writer.Sync)
            return writer.Session.Preferences.GetWorkflowByOwner(owner) as string;
    }

    /// <summary>Sets or clears the owner’s default workflow.</summary>
    public string? SetDefault(string owner, string? workflow) => writer.Write(
        () =>
    {
        if (workflow != null)
            Catalog.Version(workflow);
        writer.Session.Preferences.InsertSetDefault(owner, workflow);
        return workflow;
    });

    private sealed record AgentCheckpoint(string Binding, string Value);

    private string CheckpointKey(string run, string activity) =>
        JsonSerializer.Serialize(
            new[]
    {
                "agent",
                writer.Execution.Runs.GetWorkflowById(run),
                Blocks.BlockVersion(run),
                activity,
    });

    /// <summary>Reads the activity checkpoint for the selected model.</summary>
    public string? Checkpoint(string run, string activity, string binding)
    {
        lock (writer.Sync)
        {
            if (ReadContext(ContextId(run), CheckpointKey(run, activity)) is not { } value)
                return null;
            AgentCheckpoint checkpoint = JsonSerializer.Deserialize<AgentCheckpoint>(value)!;
            if (checkpoint.Binding != binding)
                throw new InvalidDataException("model_profile_changed");
            return checkpoint.Value;
        }
    }

    /// <summary>Stages a checkpoint in the current session context.</summary>
    public void StageCheckpoint(string run, string activity, string binding, string value) =>
        writer.Write(
            () =>
    {
        if (
            writer.Context.Contexts.ReadStageCheckpoint(run) == null
    )
            return 0;
        Checkpoint(run, activity, binding);
        string serialized = JsonSerializer.Serialize(new AgentCheckpoint(binding, value));
        Capacity.Check(
            "checkpoint",
            System.Text.Encoding.UTF8.GetByteCount(value),
            Capacity.Current.ContextBytes);
        WriteContext(ContextId(run), CheckpointKey(run, activity), "checkpoint", serialized);
        return 1;
    });
}
