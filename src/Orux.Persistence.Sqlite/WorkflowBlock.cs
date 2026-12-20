using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    /// <summary>Cancels pending interactions and child invocations for an activity visit.</summary>
    public void CancelVisit(string run, string visit) => writer.Write(
        () =>
    {
        if (writer.Exec(
            "UPDATE block_questions SET state='cancelled' " +
            "WHERE run=$0 AND visit=$1 AND state IN ('staged','pending')",
            run,
            visit
        ) > 0)
            writer.DescendantProjectionChanged(run);
        foreach ((string Id, string State) child in writer.Rows(
            "SELECT child,state FROM invocations JOIN runs ON id=child " +
            "WHERE parent=$0 AND visit=$1 AND child<>root " +
            "AND state IN ('queued','running','resuming','suspended')",
            r => (Id: r.GetString(0), State: r.GetString(1)),
            run,
            visit
        ))
        {
            CloseInteraction(child.Id, "cancelled");
            Change(child.Id, child.State == "queued" ? "cancelled" : "cancelling");
            writer.AfterCommit(() => Active.Signal(child.Id));
        }
        // The cancelled parent activity must not consume a late result. Descendant settlement
        // remains independently tracked by HasUnsettledChildren, including uncertain effects.
        writer.Exec("UPDATE invocations SET consumed=1 WHERE parent=$0 AND visit=$1", run, visit);
        return 0;
    }
    );

    /// <summary>Gets the workflow version used by the run.</summary>
    public string BlockVersion(string run)
    {
        lock (writer.Sync)
            return (string)writer.Scalar("SELECT version FROM runs WHERE id=$0", run)!;
    }

    /// <summary>Records the visit and optional outcome that replied to the invocation.</summary>
    public void SetReply(string run, string visit, string? outcome = null) =>
        writer.Write(
            () =>
        {
            int inserted = writer.Exec(
                "INSERT OR IGNORE INTO block_values VALUES($0,'reply.visit',$1)",
                run,
                visit
            );
            string? priorVisit = writer.Scalar(
                "SELECT value FROM block_values WHERE run=$0 AND name='reply.visit'",
                run
            ) as string;
            string? priorOutcome = writer.Scalar(
                "SELECT value FROM block_values WHERE run=$0 AND name='reply.outcome'",
                run
            ) as string;
            if (priorVisit != visit)
                throw new InvalidDataException("competing_replies");
            if (inserted == 0 && priorOutcome != outcome)
                throw new InvalidDataException(
                "terminal_outcome_conflict"
            );
            if (outcome != null)
                writer.Exec(
                "INSERT OR IGNORE INTO block_values VALUES($0,'reply.outcome',$1)",
                run,
                outcome
            );
            writer.ChildProjectionChanged(run);
            return 0;
        }
        );

    private string? PriorMutation(string run, string visit, string key)
    {
        // Empty text cannot encode a JSON value. A retired receipt still prevents replay.
        return writer.Rows(
            "SELECT variable,value FROM mutation_receipts WHERE run=$0 AND visit=$1",
            row => (Variable: row.GetString(0), Value: row.GetString(1)),
            run,
            visit
        ).SingleOrDefault() switch
        {
            (null, _) => null,
            (_, "") => throw new InvalidDataException("mutation_receipt_retired"),
            var (name, value) when name == key => value,
            _ => throw new InvalidDataException("mutation_receipt_conflict"),
        };
    }

    /// <summary>Applies a validated variable assignment and stores a mutation receipt.</summary>
    public string AssignTypedVariable(
        string run,
        string visit,
        WorkflowVariable variable,
        JsonElement operand,
        bool add
    ) => writer.Write(
        () =>
    {
        if (PriorMutation(run, visit, variable.Key) is string prior)
            return prior;
        string context = ContextId(run);
        bool scoped =
            variable.Scope == "session"
            && writer.Scalar("SELECT 1 FROM contexts WHERE id=$0", context) != null;
        ValueSchema schema = ValueSchema.Compile(variable.Schema);
        if (add)
        {
            string current =
                (
                    scoped
                        ? ReadContext(context, variable.Key)
                        : writer.Scalar(
            "SELECT value FROM block_values WHERE run=$0 AND name=$1",
            run,
            variable.Key
        ) as string
                ) ?? throw new InvalidDataException("Uninitialised arithmetic operand.");
            JsonElement left = JsonSerializer.Deserialize<JsonElement>(current);
            schema.Validate(left, variable.Key);
            operand = TypedWorkflow.Add(left, operand, schema.Type);
        }
        schema.Validate(operand, variable.Key, Capacity.Current);
        string output = operand.GetRawText();
        Catalog.Secrets.Reject(output);
        if (scoped)
            WriteContext(
                context,
                variable.Key,
                JsonSerializer.Serialize(variable.Schema),
                output
            );
        else
            writer.Exec(
                "INSERT OR REPLACE INTO block_values VALUES($0,$1,$2)",
                run,
                variable.Key,
                output
            );
        writer.Exec(
            "INSERT INTO mutation_receipts VALUES($0,$1,$2,$3)",
            run,
            visit,
            variable.Key,
            output
        );
        return output;
    }
    );

    /// <summary>Stores a named block value for the run.</summary>
    public void PutBlockValue(string run, string key, string value) => writer.Write(
        () =>
    {
        int count = writer.Exec(
            "INSERT OR REPLACE INTO block_values VALUES($0,$1,$2)",
            run,
            key,
            Catalog.Secrets.Redact(
            value
        )
        );
        if (key is "reply.outcome" or "reply.operation")
            writer.ChildProjectionChanged(run);
        return count;
    }
    );

    /// <summary>Reads a named block value from the run.</summary>
    public string? BlockValue(string run, string name)
    {
        lock (writer.Sync)
        {
            if (name == "input")
            {
                if (Catalog.DesignFor(BlockVersion(run))?.Callable is not { } callable)
                    return null;
                string prompt = (string)writer.Scalar("SELECT prompt FROM runs WHERE id=$0", run)!;
                return callable.Input.Type == "string" ? JsonSerializer.Serialize(prompt) : prompt;
            }
            if (
                name.StartsWith("vars.session.", StringComparison.Ordinal)
                && writer.Scalar("SELECT 1 FROM contexts WHERE id=$0", run) != null
            )
                return ReadContext(ContextId(run), name);
            return writer.Scalar(
                "SELECT value FROM block_values WHERE run=$0 AND name=$1",
                run,
                name
            ) as string;
        }
    }

    /// <summary>Appends a workflow activity event.</summary>
    public void BlockEvent(string run, string block, string visit, string type, object data) =>
        writer.Write(
            () =>
        {
            RecordOccurrenceSemantics(run, visit, type, data);
            writer.Changed(run);
            return 0;
        }
        );

    /// <summary>Stages a human interaction for an activity visit.</summary>
    public void StageQuestion(
        string run,
        string visit,
        string block,
        string kind,
        string title,
        string description,
        string[] choices
    ) =>
        writer.Write(
            () =>
            writer.Exec(
                "INSERT OR IGNORE INTO block_questions " +
                "VALUES($0,$1,$2,$3,$4,$5,$6,'staged',NULL,NULL,NULL,$7,$8,$0)",
                visit,
                run,
                block,
                kind switch
                {
                    "Text input" => "text",
                    "Confirmation" => "confirm",
                    _ => "choice",
                },
                title,
                description,
                JsonSerializer.Serialize(choices),
                Now(),
                DateTimeOffset.UtcNow.AddHours(1).ToString("O")
            )
        );

    /// <summary>Reads the recorded answer for an interaction.</summary>
    public string QuestionAnswer(string visit)
    {
        lock (writer.Sync)
            return writer.Scalar(
                    "SELECT answer FROM block_questions WHERE id=$0 AND state='resolved'",
                    visit
                ) as string
                ?? throw new InvalidDataException("pending_answer");
    }

    /// <summary>Finds the first visit whose result or question is ready.</summary>
    public string? ResolvedVisit(string run, IEnumerable<string> visits)
    {
        lock (writer.Sync)
            return visits.FirstOrDefault(
                v => Ready(run, v) ||
                writer.Scalar(
                    "SELECT id FROM block_questions q " +
                    "WHERE visit=$0 AND run=$1 AND state='resolved' AND NOT EXISTS " +
                    "(SELECT 1 FROM tool_approvals a " +
                    "WHERE a.visit=q.id AND a.call IS NOT NULL)",
                    v,
                    run
                ) != null
            );
    }

    /// <summary>Checks whether each visit has an interaction or a waiting condition.</summary>
    public bool HaveQuestions(string run, IEnumerable<string> visits)
    {
        lock (writer.Sync)
            return visits.All(
                v => Waiting(run, v) ||
                writer.Scalar(
                    """
                    SELECT id FROM block_questions q WHERE run=$0 AND visit=$1
                    AND NOT EXISTS (SELECT 1 FROM tool_approvals a
                                    WHERE a.visit=q.id AND call IS NOT NULL)
                    """,
                    run,
                    v
                ) != null
            );
    }

    /// <summary>Publishes staged interactions and updates the run state.</summary>
    public void WaitQuestions(Run run, IEnumerable<string> visits, bool quiescent = false) =>
        writer.Write(
            () =>
        {
            if (IsCancelling(run.RunId))
                return 0;
            // A native completion may commit after this dispatcher's state read.
            // Preserve its durable wakeup; the next dispatch reconciles the fresh checkpoint.
            if (run.State == "running" && writer.Scalar(
                "SELECT state FROM runs WHERE id=$0",
                run.RunId
            ) is string current && current == "resuming")
                return 0;
            if (quiescent)
                writer.Exec("INSERT OR IGNORE INTO quiet_runs VALUES($0)", run.RunId);
            else
                writer.Exec("DELETE FROM quiet_runs WHERE run=$0", run.RunId);
            ArmCalls(run.RunId, visits);
            foreach (string v in visits)
                if (
                    writer.Exec(
                        "UPDATE block_questions SET state='pending' " +
                        "WHERE visit=$0 AND run=$1 AND state='staged'",
                        v,
                        run.RunId
                    ) > 0
                )
                    writer.DescendantProjectionChanged(run.RunId);
            Change(run.RunId, ResolvedVisit(run.RunId, visits) == null ? "suspended" : "resuming");
            return 0;
        }
        );

    private List<Decision> Questions(string owner, string? id, string? run) =>
        writer.Rows(
            """
            SELECT q.id,q.run,q.kind,q.title,q.description,q.options,q.state,CASE WHEN $1 IS
                NOT NULL OR octet_length(q.answer)<=32768 THEN q.answer END,
            q.created,q.expires,q.block,r.version,$1 IS NULL AND
                    coalesce(octet_length(q.answer)>32768,0),root.session
            FROM block_questions q
            JOIN runs r ON r.id=q.run
            LEFT JOIN invocations i ON i.child=r.id
            JOIN runs root ON root.id=coalesce(i.root,r.id) AND root.owner=r.owner
            WHERE q.state!='staged'
            AND r.owner=$0 AND ($1 IS NULL OR q.id=$1)
            AND ($2 IS NULL OR q.run IN (SELECT child FROM run_tree WHERE ancestor=$2))
            ORDER BY (q.state='pending') DESC,q.rowid LIMIT 256
            """,
            r => new Decision(
                r.GetString(0),
                r.GetString(1),
                r.GetString(6) == "pending" ? 1 : 2,
                r.GetString(6),
                r.IsDBNull(7) ? null : r.GetString(7),
                r.GetString(9),
                r.GetString(2),
                r.GetString(4),
                r.GetString(8)
            )
            {
                SessionId = r.IsDBNull(13) ? null : r.GetString(13),
                ResponseOmitted = r.GetBoolean(12),
                ResponseSchema =
                    r.GetString(2) == "text"
                        ? Catalog
                            .DesignFor(r.GetString(11))
                            ?.Rows.SingleOrDefault(x => x.Id == r.GetString(10))
                            ?.ResponseSchema
                        : null,
                OptionDescriptors =
                    r.GetString(2) == "choice" && Catalog.UsesTypedData(r.GetString(11))
                        ? Catalog
                            .DesignFor(r.GetString(11))
                            ?.Rows.SingleOrDefault(x => x.Id == r.GetString(10))
                            ?.Routes.Where(e => e.Id is not ("failed" or "operational"))
                            .Select(e => new DecisionOption(e.Id, e.Label))
                            .ToArray()
                        : null,
                Question = r.GetString(3),
                Choices = JsonSerializer.Deserialize<string[]>(r.GetString(5)),
            },
            owner,
            id,
            run
        );
}
