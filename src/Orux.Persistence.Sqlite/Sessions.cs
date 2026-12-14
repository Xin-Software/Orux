using Orux.Core;
namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    /// <summary>Creates a session pinned to a workflow version.</summary>
    public RunSession CreateSession(
        string owner,
        string workflow,
        string? draftVersion = null,
        string? workspaceId = null
    ) => writer.Write(
        () =>
    {
        string version = draftVersion ?? Catalog.Version(workflow);
        if (Convert.ToInt64(
            writer.Scalar(
            "SELECT count(*) FROM sessions"
        )
        ) >= 10000)
            throw new ApiError(429, "session_capacity");
        string id = Guid.NewGuid().ToString("N");
        writer.Exec(
            "INSERT INTO sessions(id,owner,workflow) VALUES($0,$1,$2)",
            id,
            owner,
            workflow
        );
        writer.Exec("INSERT INTO session_versions VALUES($0,$1)", id, version);
        if (workspaceId != null)
        {
            Resource environment = Catalog.Discover(owner)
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
    );

    private const string SessionColumns = """
        SELECT s.id,s.workflow,s.revision,v.version,l.title,coalesce(l.archived,0), w.workspace
        FROM sessions s
        LEFT JOIN session_workspaces w ON w.session=s.id
        LEFT JOIN session_versions v ON v.session=s.id
        LEFT JOIN session_labels l ON l.session=s.id
        """;

    /// <summary>Lists an owner’s active sessions.</summary>
    public List<RunSession> Sessions(string owner) => Sessions(owner, false);

    /// <summary>Lists sessions with the selected archived status.</summary>
    public List<RunSession> Sessions(string owner, bool archived)
    {
        lock (writer.Sync)
            return writer.Rows(
                SessionColumns + " WHERE s.owner=$0 AND coalesce(l.archived,0)=$1"
                    + " ORDER BY s.rowid DESC LIMIT 100",
                ReadSession,
                owner,
                archived
            );
    }

    /// <summary>Returns a session owned by the given subject.</summary>
    public RunSession Session(string owner, string id)
    {
        lock (writer.Sync)
            return writer.Rows(
                SessionColumns + " WHERE s.owner=$0 AND s.id=$1",
                ReadSession,
                owner,
                id
            )
                .SingleOrDefault() ?? throw new ApiError(404, "unknown_session");
    }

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

    private RunSession ReadSession(Microsoft.Data.Sqlite.SqliteDataReader r) => new(
        r.GetString(0),
        r.GetString(1),
        r.GetInt64(2),
        r.IsDBNull(3) ? null : r.GetString(3)
    )
    {
        Title = r.IsDBNull(4) ? null : r.GetString(4),
        Archived = r.GetBoolean(5),
        Entry = Catalog.Entry(r.IsDBNull(3) ? null : r.GetString(3)),
        WorkspaceId = r.IsDBNull(6) ? null : r.GetString(6),
        Workspace = r.GetString(1) == "workspace-agent" || Catalog.DesignFor(
            r.IsDBNull(3) ? null : r.GetString(3)
        )?.Rows.Any(
            row => row.Tools?.Any(t => t is "list_files" or "read_file" or "write_file") == true
        ) == true
    };

    /// <summary>Checks whether the run’s workflow allows the model profile.</summary>
    public bool AllowsModel(string run, string alias)
    {
        lock (writer.Sync)
            return writer.Scalar("SELECT workflow FROM runs WHERE id=$0", run) is string workflow &&
                Catalog.Models.Any(p => p.Id == alias && p.Workflows.Contains(workflow));
    }

    /// <summary>Returns recent conversational messages for the run.</summary>
    public List<(bool User, string Text)> ChatHistory(string run)
    {
        lock (writer.Sync)
        {
            List<(bool, string)> messages = [];
            foreach ((string Run, string Prompt, string? Result) turn in writer.Rows(
                """
                SELECT id,prompt,result FROM (SELECT rowid,id,prompt,result FROM runs
                WHERE session=(SELECT session FROM runs WHERE id=$0)
                AND id!=$0 AND state='completed' ORDER BY rowid DESC LIMIT 16) ORDER BY rowid
                """,
                r => (
                    Run: r.GetString(0),
                    Prompt: r.GetString(1),
                    Result: r.IsDBNull(2) ? null : r.GetString(2)
                ),
                run
            ))
            {
                if (turn.Prompt.Length > 0)
                    messages.Add((true, turn.Prompt));
                foreach (AnsweredQuestion question in Answered(turn.Run))
                {
                    messages.Add((false, question.Question)); messages.Add((true, question.Answer));
                }
                if (turn.Result != null)
                    messages.Add((false, turn.Result));
            }
            return messages;
        }
    }
    private sealed record AnsweredQuestion(string Question, string Answer);
    private List<AnsweredQuestion> Answered(string run) => writer.Rows(
        """
        SELECT description,answer FROM block_questions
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
                SELECT id,prompt,result,state,
                (SELECT json_group_array(label) FROM (
                    SELECT 'tool.' || status || COALESCE(' ' || tool,'') AS label
                    FROM local_calls WHERE run=t.id ORDER BY rowid LIMIT 32
                )), (
                    SELECT CASE WHEN json_valid(body)
                        THEN json_type(body,'$.customProperties.oruxData') END
                    FROM workflow_revisions WHERE version=t.version
                )
                FROM (SELECT rowid AS position,id,prompt,result,state,version FROM runs
                    WHERE session=$0 AND owner=$1 ORDER BY rowid DESC LIMIT 16) t ORDER BY position
                """,
                r => new
                {
                    runId = r.GetString(0),
                    prompt = r.GetString(1),
                    hasTypedResult = !r.IsDBNull(5) && !r.IsDBNull(2),
                    result = r switch
                    {
                        _ when r.IsDBNull(2) => null,
                        _ when r.IsDBNull(5) => (object)r.GetString(2),
                        _ => System.Text.Json.JsonSerializer
                            .Deserialize<System.Text.Json.JsonElement>(r.GetString(2))
                    },
                    state = r.GetString(3),
                    activity =
                        System.Text.Json.JsonSerializer.Deserialize<string[]>(r.GetString(4)),
                    questions = Answered(r.GetString(0))
                },
                id,
                owner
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

    private Dictionary<string, AgentCheckpoint> AgentCheckpoints(string run)
    {
        string? serialized = writer.Scalar(
            """
            SELECT coalesce((SELECT checkpoint FROM session_updates WHERE run=r.id),s.checkpoint)
            FROM runs r JOIN sessions s ON s.id=r.session WHERE r.id=$0
            """,
            run
        ) as string;
        return serialized == null
            ? []
            : System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, AgentCheckpoint>>(
                serialized
            )!;
    }

    /// <summary>Returns a checkpoint belonging to the given activity and model binding.</summary>
    public string? Checkpoint(string run, string activity, string binding)
    {
        lock (writer.Sync)
        {
            AgentCheckpoint? checkpoint = AgentCheckpoints(run).GetValueOrDefault(activity);
            if (checkpoint != null && checkpoint.Binding != binding)
                throw new InvalidDataException("model_profile_changed");
            return checkpoint?.Value;
        }
    }

    /// <summary>Stages a checkpoint update for a running session.</summary>
    public void StageCheckpoint(
        string run,
        string activity,
        string binding,
        string value
    ) => writer.Write(
        () =>
    {
        Dictionary<string, AgentCheckpoint> checkpoints = AgentCheckpoints(run);
        if (checkpoints.TryGetValue(
            activity,
            out AgentCheckpoint? previous
        ) && previous.Binding != binding)
            throw new InvalidDataException("model_profile_changed");
        checkpoints[activity] = new(binding, value);
        string serialized = System.Text.Json.JsonSerializer.Serialize(checkpoints);
        if (System.Text.Encoding.UTF8.GetByteCount(serialized) > 65536)
            throw new InvalidOperationException("session_limit");
        return writer.Exec(
            """
            INSERT OR REPLACE INTO session_updates(run,binding,checkpoint)
            SELECT id,'agents-v1',$1 FROM runs
            WHERE id=$0 AND session IS NOT NULL AND state='running'
            """,
            run,
            serialized
        );
    }
    );
}
