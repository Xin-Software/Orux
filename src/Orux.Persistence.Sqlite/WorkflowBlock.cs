using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class BlockCommands
{
    /// <summary>Cancels pending interactions and child invocations for an activity visit.</summary>
    public void CancelVisit(string run, string visit) => writer.Write(
        () =>
    {
        if (writer.Execution.BlockQuestions.UpdateCancelVisit(run, visit) > 0)
            writer.DescendantProjectionChanged(run);
        foreach ((string Id, string State) child in writer.Execution.Invocations.CancelVisit(
            run,
            visit)
            .Select(r => (Id: r.Child, State: r.State)).ToList())
        {
            Runs.CloseInteraction(child.Id, "cancelled");
            Runs.Change(child.Id, child.State == "queued" ? "cancelled" : "cancelling");
            writer.AfterCommit(() => Active.Signal(child.Id));
        }
        // The cancelled parent activity must not consume a late result. Descendant settlement
        // remains independently tracked by HasUnsettledChildren, including uncertain effects.
        writer.Execution.Invocations.UpdateCancelVisit(run, visit);
        return 0;
    });

    /// <summary>Gets the workflow version used by the run.</summary>
    public string BlockVersion(string run)
    {
        lock (writer.Sync)
            return (string)writer.Execution.Runs.GetVersionById(run)!;
    }

    /// <summary>Records the visit and optional outcome that replied to the invocation.</summary>
    public void SetReply(string run, string visit, string? outcome = null) =>
        writer.Write(() => SetReplyCore(run, visit, outcome));

    private int SetReplyCore(string run, string visit, string? outcome)
    {
        int inserted = writer.Execution.BlockValues.InsertSetReplyCoreRun(run, visit);
        string? priorVisit = writer.Execution.BlockValues.ReadSetReplyCoreValue(run) as string;
        string? priorOutcome = writer.Execution.BlockValues.ReadSetReplyCore(run) as string;
        if (priorVisit != visit)
            throw new InvalidDataException("competing_replies");
        if (inserted == 0 && priorOutcome != outcome)
            throw new InvalidDataException(
                "terminal_outcome_conflict");
        if (outcome != null)
            writer.Execution.BlockValues.InsertSetReplyCore(run, outcome);
        writer.ChildProjectionChanged(run);
        return 0;
    }

    private string? PriorMutation(string run, string visit, string key)
    {
        // Empty text cannot encode a JSON value. A retired receipt still prevents replay.
        return writer.Execution.MutationReceipts.PriorMutation(run, visit)
            .Select(row => (Variable: row.Variable, Value: row.Value)).SingleOrDefault() switch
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
        bool add) => writer.Write(
            () =>
    {
        if (PriorMutation(run, visit, variable.Key) is string prior)
            return prior;
        string context = Sessions.ContextId(run);
        bool scoped =
        variable.Scope == "session"
        && writer.Context.Contexts.HasId(context) != null;
        ValueSchema schema = ValueSchema.Compile(variable.Schema);
        if (add)
        {
            string current =
                (
                    scoped
                        ? Sessions.ReadContext(context, variable.Key)
                        : writer.Execution.BlockValues
                            .ReadAssignTypedVariable(run, variable.Key) as string
                ) ?? throw new InvalidDataException("Uninitialised arithmetic operand.");
            JsonElement left = JsonSerializer.Deserialize<JsonElement>(current);
            schema.Validate(left, variable.Key);
            operand = TypedWorkflow.Add(left, operand, schema.Type);
        }
        schema.Validate(operand, variable.Key, Capacity.Current);
        string output = operand.GetRawText();
        Catalog.Secrets.Reject(output);
        if (scoped)
            Sessions.WriteContext(
                context,
                variable.Key,
                JsonSerializer.Serialize(variable.Schema),
                output);
        else
            writer.Execution.BlockValues.InsertAssignTypedVariable(run, variable.Key, output);
        writer.Execution.MutationReceipts.InsertAssignTypedVariable(
            run,
            visit,
            variable.Key,
            output);
        return output;
    });

    /// <summary>Stores a named block value for the run.</summary>
    public void PutBlockValue(string run, string key, string value) => writer.Write(
        () =>
    {
        int count = writer.Execution.BlockValues.InsertPutBlockValue(
                        run,
                        key,
                        Catalog.Secrets.Redact(
                            value));
        if (key is "reply.outcome" or "reply.operation")
            writer.ChildProjectionChanged(run);
        return count;
    });

    /// <summary>Reads a named block value from the run.</summary>
    public string? BlockValue(string run, string name)
    {
        lock (writer.Sync)
        {
            if (name == "input")
            {
                if (Catalog.DesignFor(BlockVersion(run))?.Callable is not { } callable)
                    return null;
                string prompt = (string)writer.Execution.Runs.GetPromptById(run)!;
                return callable.Input.Type == "string" ? JsonSerializer.Serialize(prompt) : prompt;
            }
            if (
                name.StartsWith("vars.session.", StringComparison.Ordinal)
                && writer.Context.Contexts.HasId(run) != null
            )
                return Sessions.ReadContext(Sessions.ContextId(run), name);
            return writer.Execution.BlockValues.ReadBlockValue(run, name) as string;
        }
    }

    /// <summary>Appends a workflow activity event.</summary>
    public void BlockEvent(string run, string block, string visit, string type, object data) =>
        writer.Write(
            () =>
        {
            Records.RecordOccurrenceSemantics(run, visit, type, data);
            writer.Changed(run);
            return 0;
        });

    /// <summary>Stages a human interaction for an activity visit.</summary>
    public void StageQuestion(
        string run,
        string visit,
        string block,
        string kind,
        string title,
        string description,
        string[] choices) =>
        writer.Write(
            () =>
            writer.Execution.BlockQuestions.InsertStageQuestion(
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
                DateTimeOffset.UtcNow.AddHours(1).ToString("O")));

    /// <summary>Reads the recorded answer for an interaction.</summary>
    public string QuestionAnswer(string visit)
    {
        lock (writer.Sync)
            return writer.Execution.BlockQuestions.ReadQuestionAnswer(visit) as string
                ?? throw new InvalidDataException("pending_answer");
    }

    /// <summary>Finds the first visit whose result or question is ready.</summary>
    public string? ResolvedVisit(string run, IEnumerable<string> visits)
    {
        lock (writer.Sync)
            return visits.FirstOrDefault(
                v => Calls.Ready(run, v) ||
                writer.Execution.BlockQuestions.ReadResolvedVisit(v, run) != null);
    }

    /// <summary>Checks whether each visit has an interaction or a waiting condition.</summary>
    public bool HaveQuestions(string run, IEnumerable<string> visits)
    {
        lock (writer.Sync)
            return visits.All(
                v => Calls.Waiting(run, v) ||
                writer.Execution.BlockQuestions.ReadHaveQuestions(run, v) != null);
    }

    /// <summary>Publishes staged interactions and updates the run state.</summary>
    public void WaitQuestions(Run run, IEnumerable<string> visits, bool quiescent = false) =>
        writer.Write(
            () =>
        {
            if (Runs.IsCancelling(run.RunId))
                return 0;
            // A native completion may commit after this dispatcher's state read.
            // Preserve its durable wakeup; the next dispatch reconciles the fresh checkpoint.
            if (run.State == "running"
                && writer.Execution.Runs.GetStateById(run.RunId) is string current && current ==
                    "resuming")
                return 0;
            if (quiescent)
                writer.Execution.Runs.MarkQuiet(run.RunId);
            else
                writer.Execution.Runs.ClearQuiet(run.RunId);
            Calls.ArmCalls(run.RunId, visits);
            foreach (string v in visits)
                if (
                    writer.Execution.BlockQuestions.UpdateWaitQuestions(v, run.RunId) > 0
                )
                    writer.DescendantProjectionChanged(run.RunId);
            Runs.Change(
                run.RunId,
                ResolvedVisit(run.RunId, visits) == null ? "suspended" : "resuming");
            return 0;
        });

    internal List<Decision> Questions(string owner, string? id, string? run) =>
        writer.Execution.BlockQuestions.Questions(owner, id, run).Select(r => new Decision(
            r.Id,
            r.Run,
            r.State == "pending" ? 1 : 2,
            r.State,
            r.Answer,
            r.Expires,
            r.Kind,
            r.Description,
            r.Created)
        {
            SessionId = r.Session,
            ResponseOmitted = r.ResponseOmitted,
            ResponseSchema =
            r.Kind == "text"
            ? Catalog
                .DesignFor(r.Version)
                ?.Rows.SingleOrDefault(x => x.Id == r.Block)
                ?.ResponseSchema
            : null,
            OptionDescriptors =
            r.Kind == "choice" && Catalog.UsesTypedData(r.Version)
            ? Catalog
                .DesignFor(r.Version)
                ?.Rows.SingleOrDefault(x => x.Id == r.Block)
                ?.Routes.Where(e => e.Id is not ("failed" or "operational"))
                .Select(e => new DecisionOption(e.Id, e.Label))
                .ToArray()
            : null,
            Question = r.Title,
            Choices = JsonSerializer.Deserialize<string[]>(r.Options),
        }).ToList();

    string? IBlockState.SessionBoundary(string run, string block, string? winner) =>
        Sessions.SessionBoundary(run, block, winner);

    void IBlockState.RouteInput(
        string run,
        string source,
        string target,
        string value,
        string[]? grants,
        bool persistValue) => Tools.RouteInput(run, source, target, value, grants, persistValue);

    void IBlockState.RecordOperationalResult(
        string run,
        string visit,
        UnsuccessfulCase resultCase,
        bool produced,
        OperationalOrigin origin) =>
        Records.RecordOperationalResult(run, visit, resultCase, produced, origin);
}
