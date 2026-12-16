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
        string? environmentId = null
    ) => writer.Write(() => NewSession(owner, workflow, draftVersion, workspaceId, environmentId));

    private RunSession NewSession(
        string owner,
        string workflow,
        string? draftVersion,
        string? workspaceId,
        string? environmentId
    )
    {
        if (workflow.Length > 0 && draftVersion == null)
            Catalog.Version(workflow);
        if (Convert.ToInt64(writer.Scalar("SELECT count(*) FROM sessions")) >= 10000)
            throw new ApiError(429, "session_capacity");
        string id = Guid.NewGuid().ToString("N");
        writer.Exec(
            "INSERT INTO sessions(id,owner,workflow) VALUES($0,$1,$2)",
            id,
            owner,
            workflow
        );
        if (draftVersion != null)
            writer.Exec("INSERT INTO draft_sessions VALUES($0,$1)", id, draftVersion);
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
            writer.Exec(
                "INSERT INTO session_environments VALUES($0,$1,$2)",
                id,
                environmentId,
                resource.Revision
            );
        }
        if (workspaceId != null)
        {
            Resource environment =
                Catalog
                    .Discover(owner)
                .SingleOrDefault(r => r.Type == "workspace" && r.Id == workspaceId)
                ?? throw new ApiError(403, "workspace_unavailable");
            writer.Exec(
                "INSERT INTO session_workspaces VALUES($0,$1,$2)",
                id,
                workspaceId,
                environment.Revision
            );
        }
        return Session(owner, id);
    }

    private const string SessionColumns = """
        SELECT s.id,s.workflow,s.revision,v.version,l.title,coalesce(l.archived,0), w.workspace,
        (SELECT environment FROM session_environments WHERE session=s.id)
        """;

    private const string SessionTables = """
        FROM sessions s
        LEFT JOIN session_workspaces w ON w.session=s.id LEFT JOIN draft_sessions v ON
            v.session=s.id LEFT JOIN session_labels l ON l.session=s.id
        """;

    /// <summary>Lists active sessions for the owner.</summary>
    public List<RunSession> Sessions(string owner) => Sessions(owner, false);

    /// <summary>Lists sessions in the selected archive view.</summary>
    public List<RunSession> Sessions(string owner, bool archived)
    {
        lock (writer.Sync)
            return writer.Rows(
                $"""
                {SessionColumns},r.workflow,r.state,r.created
                {SessionTables}
                LEFT JOIN runs r ON r.rowid=(
                    SELECT rowid FROM runs WHERE session=s.id AND owner=s.owner
                    ORDER BY rowid DESC LIMIT 1
                )
                WHERE s.owner=$0 AND s.id NOT IN (SELECT session FROM child_sessions)
                    AND coalesce(l.archived,0)=$1
                ORDER BY s.rowid DESC LIMIT 100
                """,
                r => ReadSession(r) with
                {
                    LatestRun = r.IsDBNull(8)
                        ? null
                        : new SessionRunSummary(r.GetString(8), r.GetString(9), r.GetString(10)),
                },
                owner,
                archived
            );
    }

    /// <summary>Returns a session owned by the given subject.</summary>
    public RunSession Session(string owner, string id)
    {
        lock (writer.Sync)
            return writer.Rows(
                SessionColumns + " " + SessionTables + " WHERE s.owner=$0 AND s.id=$1",
                ReadSession,
                owner,
                id
            )
                .SingleOrDefault() ?? throw new ApiError(404, "unknown_session");
    }

    /// <summary>Gets session details and any verified provider rejection holding it.</summary>
    public RunSession SessionDetails(string owner, string id)
    {
        lock (writer.Sync)
            return Session(owner, id) with { DeniedRunId = DeniedRun(owner, id) };
    }

    // Older servers saved the rejection reason on the run, not the model attempt.
    // Only a single attempt without any other operations is unambiguous.
    private string? DeniedRun(string owner, string session) => writer.Scalar(
        """
        SELECT r.id FROM checkouts c JOIN runs r ON r.id=c.holder
        JOIN reasons d ON d.run=r.id JOIN attempts a ON a.run=r.id
        JOIN usage_detail u ON u.attempt=a.id
        WHERE c.resource='session/'||$1 AND r.session=$1 AND r.owner=$0
        AND r.state='uncertain' AND d.reason='provider_access_denied'
        AND a.state='uncertain' AND a.input IS NULL AND a.output IS NULL
        AND NOT EXISTS (SELECT 1 FROM attempts WHERE run=r.id AND id<>a.id)
        AND NOT EXISTS (SELECT 1 FROM dispatching WHERE run=r.id)
        AND NOT EXISTS (SELECT 1 FROM invocations WHERE root=r.id OR child=r.id)
        AND NOT EXISTS (SELECT 1 FROM external WHERE run=r.id)
        AND NOT EXISTS (SELECT 1 FROM local_calls WHERE run=r.id)
        AND NOT EXISTS (SELECT 1 FROM local_intents WHERE run=r.id)
        """,
        owner,
        session
    ) as string;

    /// <summary>Fails a verified access denial without replaying or publishing the run.</summary>
    public Run ResolveDenial(string owner, string session, string run) => writer.Write(
        () =>
        {
            if (DeniedRun(owner, session) != run)
                throw new ApiError(409, "session_denial_not_resolvable");
            writer.Exec(
                """
                UPDATE attempts SET state='settled',input=0,output=0,settled=$1,
                    finish='provider_access_denied' WHERE run=$0
                """,
                run,
                Now()
            );
            if (Ambiguous(run))
                throw new ApiError(409, "session_denial_not_resolvable");
            Change(run, "failed");
            ReleaseIfIdle(run);
            return Get(owner, run);
        }
    );

    /// <summary>Updates the title or archived status of a session.</summary>
    public RunSession LabelSession(
        string owner,
        string id,
        string? title,
        bool? archived
    ) => writer.Write(
        () =>
    {
        RunSession current = Session(owner, id);
        if (title != null)
        {
            if (title.Length > 96 || title.Any(char.IsControl))
                throw new ApiError(422, "invalid_session_title");
            Catalog.Secrets.Reject(title);
        }
        writer.Exec(
            "INSERT INTO session_labels VALUES($0,$1,$2) ON CONFLICT(session) DO UPDATE "
                + "SET title=excluded.title,archived=excluded.archived",
            id,
            title?.Trim() ?? current.Title,
            archived ?? current.Archived
        );
        return Session(owner, id);
    }
    );

    private RunSession ReadSession(Microsoft.Data.Sqlite.SqliteDataReader r)
    {
        string workflow = r.GetString(1);
        bool draft = !r.IsDBNull(3);
        string? version = draft
            ? r.GetString(3)
            : Catalog.Active.GetValueOrDefault(workflow)
                ?? Catalog.Builtins.GetValueOrDefault(workflow);
        return new(r.GetString(0), workflow, r.GetInt64(2), version)
        {
            Draft = draft,
            EnvironmentId = r.IsDBNull(7) ? null : r.GetString(7),
            Title = r.IsDBNull(4) ? null : r.GetString(4),
            Archived = r.GetBoolean(5),
            Entry = Catalog.Entry(version),
            WorkspaceId = r.IsDBNull(6) ? null : r.GetString(6),
            Workspace =
                workflow == "workspace-agent"
                || Catalog
                    .DesignFor(version)
                    ?.Rows.Any(
                        row =>
                        row.Tools?.Any(t => t is "list_files" or "read_file" or "write_file")
                        == true
                    ) == true,
        };
    }

    /// <summary>Checks whether the run’s workflow allows the model profile.</summary>
    public bool AllowsModel(string run, string alias)
    {
        lock (writer.Sync)
            return writer.Scalar("SELECT workflow FROM runs WHERE id=$0", run) is string workflow &&
                Catalog.Models.Any(p => p.Id == alias && p.Workflows.Contains(workflow));
    }

    private sealed record AnsweredQuestion(string Question, string Answer);

    private List<AnsweredQuestion> Answered(string run) =>
        writer.Rows(
                """
        SELECT description,CASE WHEN octet_length(answer)>32768 THEN
            '[Large response omitted]' ELSE answer END FROM block_questions
        WHERE run=$0 AND state='resolved' ORDER BY rowid
        """,
        r => new AnsweredQuestion(r.GetString(0), r.GetString(1)),
        run
    );

    /// <summary>Returns recent runs and tool summaries for the session.</summary>
    public object Transcript(string owner, string id)
    {
        lock (writer.Sync)
        {
            Session(owner, id);
            return writer.Rows(
                """
                SELECT id,CASE WHEN octet_length(prompt)>65536 THEN '[Large input omitted]'
                    ELSE prompt END,
                    CASE WHEN octet_length(result)<=65536 THEN result END,state,
                (SELECT json_group_array(label) FROM (
                    SELECT 'tool.' || status || COALESCE(' ' || tool,'') AS label
                    FROM local_calls WHERE run=t.id ORDER BY rowid LIMIT 32
                )), (
                    SELECT CASE WHEN json_valid(body)
                        THEN json_type(body,'$.customProperties.oruxData') END
                    FROM workflow_revisions WHERE version=t.version
                )
                ,coalesce(octet_length(result)>65536,0),
                (SELECT json_group_array(json_object(
                    'id',id,'status',status,'availability',evidence_availability,
                    'command',json_extract(result,'$.command'),
                    'output',json_extract(result,'$.result'),
                    'reason',json_extract(result,'$.reason')
                )) FROM (
                    SELECT id,status,evidence_availability,result FROM (
                        SELECT rowid AS position,id,status,evidence_availability,result
                        FROM local_calls WHERE run=t.id AND tool=$2 ORDER BY rowid DESC LIMIT 32
                    ) ORDER BY position
                )), (SELECT reason FROM reasons WHERE run=t.id)
                FROM (SELECT rowid AS position,id,prompt,result,state,version FROM runs
                    WHERE session=$0 AND owner=$1 ORDER BY rowid DESC LIMIT 16) t ORDER BY position
                """,
                r =>
                {
                    string? result = r.IsDBNull(2) ? null : r.GetString(2);
                    bool typed = result != null && !r.IsDBNull(5);
                    return new
                    {
                        runId = r.GetString(0),
                        prompt = r.GetString(1),
                        hasTypedResult = typed,
                        result = typed ? (object)JsonSerializer.Deserialize<JsonElement>(result!)
                            : result,
                        state = r.GetString(3),
                        activity = JsonSerializer.Deserialize<string[]>(r.GetString(4)),
                        resultOmitted = r.GetBoolean(6),
                        shellCalls = JsonSerializer.Deserialize<JsonElement>(r.GetString(7)),
                        reason = Text(r, 8),
                        questions = Answered(r.GetString(0)),
                    };
                },
                id,
                owner,
                BuiltInTools.Shell
            );
        }
    }

    /// <summary>Returns the owner’s configured default workflow, if any.</summary>
    public string? Default(string owner)
    {
        lock (writer.Sync)
            return writer.Scalar(
                "SELECT workflow FROM preferences WHERE owner=$0",
                owner
            ) as string;
    }

    /// <summary>Sets or clears the owner’s default workflow.</summary>
    public string? SetDefault(string owner, string? workflow) => writer.Write(
        () =>
    {
        if (workflow != null)
            Catalog.Version(workflow);
        writer.Exec(
            "INSERT INTO preferences VALUES($0,$1) ON CONFLICT(owner) DO UPDATE "
                + "SET workflow=excluded.workflow",
            owner,
            workflow
        );
        return workflow;
    }
    );

    private sealed record AgentCheckpoint(string Binding, string Value);

    private string CheckpointKey(string run, string activity) =>
        JsonSerializer.Serialize(
            new[]
    {
                "agent",
                writer.Scalar("SELECT workflow FROM runs WHERE id=$0", run),
                BlockVersion(run),
                activity,
    }
        );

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
            writer.Scalar(
                "SELECT 1 FROM contexts JOIN runs USING(id) WHERE id=$0 AND state='running'",
                run
            ) == null
        )
            return 0;
        Checkpoint(run, activity, binding);
        string serialized = JsonSerializer.Serialize(new AgentCheckpoint(binding, value));
        Capacity.Check(
            "checkpoint",
            System.Text.Encoding.UTF8.GetByteCount(value),
            Capacity.Current.ContextBytes
    );
        WriteContext(ContextId(run), CheckpointKey(run, activity), "checkpoint", serialized);
        return 1;
    }
        );
}
