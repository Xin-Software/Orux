using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    /// <summary>Creates a session with optional workspace and environment grants.</summary>
    public RunSession CreateSession(
        string owner,
        string workflow,
        string? draftVersion = null,
        string? workspaceId = null,
        string? environmentId = null) => writer.Write(() =>
             NewSession(owner, workflow, draftVersion, workspaceId, environmentId));

    private RunSession NewSession(
        string owner,
        string workflow,
        string? draftVersion,
        string? workspaceId,
        string? environmentId)
    {
        if (workflow.Length > 0 && draftVersion == null)
            Catalog.Version(workflow);
        string id = writer.Session.Create(owner, workflow, draftVersion);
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
            writer.Session.SessionEnvironments.InsertPinProfile(
                id,
                environmentId,
                resource.Revision);
        }
        if (workspaceId != null)
        {
            Resource workspace = Catalog.Discover(owner)
                .SingleOrDefault(r => r.Type == "workspace" && r.Id == workspaceId)
                ?? throw new ApiError(403, "workspace_unavailable");
            writer.Session.SessionWorkspaces.Insert(id, workspaceId, workspace.Revision);
        }
        return Session(owner, id);
    }

    /// <summary>Lists active sessions for the owner.</summary>
    public List<RunSession> Sessions(string owner) => Sessions(owner, false);

    /// <summary>Lists sessions in the selected archive view.</summary>
    public List<RunSession> Sessions(string owner, bool archived)
    {
        lock (writer.Sync)
            return writer.Session.Sessions.List(owner, archived).Select(r => ReadSession(r) with
            {
                LatestRun = r.LatestWorkflow is null
                ? null
                : new SessionRunSummary(r.LatestWorkflow!, r.State, r.Created),
            }).ToList();
    }

    /// <summary>Returns a session owned by the given subject.</summary>
    public RunSession Session(string owner, string id)
    {
        lock (writer.Sync)
            return writer.Session.Sessions.Session(owner, id)
                .Select(ReadSession).SingleOrDefault()
                    ?? throw new ApiError(404, "unknown_session");
    }

    /// <summary>Gets session details including any uncertain execution holding it.</summary>
    public RunSession SessionDetails(string owner, string id)
    {
        lock (writer.Sync)
            return Session(owner, id) with { BlockingRunId = BlockingRun(owner, id) };
    }

    private string? BlockingRun(string owner, string session) =>
        writer.Session.Checkouts.ReadBlockingRun(owner, session) as string;

    /// <summary>Releases an uncertain execution without replaying or settling it.</summary>
    public Run ContinueSession(string owner, string session, string run) => writer.Write(
        () => ReleaseBlocker(owner, session, run));

    private Run ReleaseBlocker(string owner, string session, string run)
    {
        if (BlockingRun(owner, session) != run)
            throw new ApiError(409, "session_blocker_changed");
        if (CheckoutTree(run).Any(
            member => member.Busy || !IsTerminal(member.State) || Active.HasOperation(member.Id)))
            throw new ApiError(409, "execution_still_active");
        ReleaseCheckout(run);
        RetireContexts(run);
        return Get(owner, run);
    }

    /// <summary>Updates the title or archived status of a session.</summary>
    public RunSession LabelSession(
        string owner,
        string id,
        string? title,
        bool? archived) => writer.Write(
            () =>
    {
        RunSession current = Session(owner, id);
        if (title != null)
        {
            if (title.Length > 96 || title.Any(char.IsControl))
                throw new ApiError(422, "invalid_session_title");
            Catalog.Secrets.Reject(title);
        }
        writer.Session.SetLabel(
            id,
            title?.Trim() ?? current.Title,
            archived ?? current.Archived);
        return Session(owner, id);
    });

    private RunSession ReadSession(SessionsMap.SessionRow r)
    {
        string workflow = r.Workflow;
        bool draft = r.Version is not null;
        string? version = draft
            ? r.Version!
            : Catalog.Active.GetValueOrDefault(workflow)
                ?? Catalog.Builtins.GetValueOrDefault(workflow);
        return new(r.Id, workflow, r.Revision, version)
        {
            Draft = draft,
            EnvironmentId = r.Environment,
            Title = r.Title,
            Archived = r.Archived,
            Entry = Catalog.Entry(version),
            WorkspaceId = r.Workspace,
            Workspace =
                workflow == "workspace-agent"
                || Catalog
                    .DesignFor(version)
                    ?.Rows.Any(
                        row =>
                        row.Tools?.Any(t => t is "list_files" or "read_file" or "write_file")
                        == true) == true,
        };
    }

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
                BlockVersion(run),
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
