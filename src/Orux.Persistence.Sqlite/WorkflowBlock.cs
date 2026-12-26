using Orux.Application;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteBlockState
{
    /// <summary>Cancels pending interactions and child invocations for an activity visit.</summary>
    public void CancelVisit(string run, string visit) =>
        _ = writer.Commands.Send<CancelVisitCommand, int>(
            new CancelVisitCommand(run, visit)).Value;

    /// <summary>Gets the workflow version used by the run.</summary>
    public string BlockVersion(string run) =>
        writer.Queries.Get<BlockVersionQuery, string>(
            new BlockVersionQuery(run)).Value;

    /// <summary>Records the visit and optional outcome that replied to the invocation.</summary>
    public void SetReply(string run, string visit, string? outcome = null) =>
        _ = writer.Commands.Send<SetReplyCommand, int>(
            new SetReplyCommand(run, visit, outcome)).Value;

    internal int SetReplyCore(string run, string visit, string? outcome)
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

    internal string? PriorMutation(string run, string visit, string key)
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
        bool add) => writer.Commands.Send<AssignTypedVariableCommand, string>(
            new AssignTypedVariableCommand(run, visit, variable, operand, add)).Value;

    /// <summary>Stores a named block value for the run.</summary>
    public void PutBlockValue(string run, string key, string value) =>
        _ = writer.Commands.Send<PutBlockValueCommand, int>(
            new PutBlockValueCommand(run, key, value)).Value;

    /// <summary>Reads a named block value from the run.</summary>
    public string? BlockValue(string run, string name) =>
        writer.Queries.Get<BlockValueQuery, string?>(
            new BlockValueQuery(run, name)).Value;

    /// <summary>Appends a workflow activity event.</summary>
    public void BlockEvent(string run, string block, string visit, string type, object data) =>
        _ = writer.Commands.Send<BlockEventCommand, int>(
            new BlockEventCommand(run, visit, type, data)).Value;

    /// <summary>Stages a human interaction for an activity visit.</summary>
    public void StageQuestion(
        string run,
        string visit,
        string block,
        string kind,
        string title,
        string description,
        string[] choices) =>
        _ = writer.Commands.Send<StageQuestionCommand, int>(
            new StageQuestionCommand(run, visit, block, kind, title, description, choices)).Value;

    /// <summary>Reads the recorded answer for an interaction.</summary>
    public string QuestionAnswer(string visit) =>
        writer.Queries.Get<QuestionAnswerQuery, string>(
            new QuestionAnswerQuery(visit)).Value;

    /// <summary>Finds the first visit whose result or question is ready.</summary>
    public string? ResolvedVisit(string run, IEnumerable<string> visits) =>
        writer.Queries.Get<ResolvedVisitQuery, string?>(
            new ResolvedVisitQuery(run, visits)).Value;

    /// <summary>Checks whether each visit has an interaction or a waiting condition.</summary>
    public bool HaveQuestions(string run, IEnumerable<string> visits) =>
        writer.Queries.Get<HaveQuestionsQuery, bool>(
            new HaveQuestionsQuery(run, visits)).Value;

    /// <summary>Publishes staged interactions and updates the run state.</summary>
    public void WaitQuestions(Run run, IEnumerable<string> visits, bool quiescent = false) =>
        _ = writer.Commands.Send<WaitQuestionsCommand, int>(
            new WaitQuestionsCommand(run, visits, quiescent)).Value;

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

internal sealed record CancelVisitCommand(string Run, string Visit)
    : ICommand<int>;

internal sealed class CancelVisitHandler(
    SqliteWriteContext writer,
    ActiveRunRegistry Active,
    SqliteBlockState ledger)
    : CommandHandler<CancelVisitCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(CancelVisitCommand message)
    {
        string run = message.Run;
        string visit = message.Visit;
        if (writer.Execution.BlockQuestions.UpdateCancelVisit(run, visit) > 0)
            writer.DescendantProjectionChanged(run);
        foreach ((string Id, string State) child in writer.Execution.Invocations.CancelVisit(
            run,
            visit)
            .Select(r => (Id: r.Child, State: r.State)).ToList())
        {
            ledger.Runs.CloseInteraction(child.Id, "cancelled");
            ledger.Runs.Change(child.Id, child.State == "queued" ? "cancelled" : "cancelling");
            writer.AfterCommit(() => Active.Signal(child.Id));
        }
        // The cancelled parent activity must not consume a late result. Descendant settlement
        // remains independently tracked by HasUnsettledChildren, including uncertain effects.
        writer.Execution.Invocations.UpdateCancelVisit(run, visit);
        return 0;
    }
}

internal sealed record BlockVersionQuery(string Run)
    : IQuery<string>;

internal sealed class BlockVersionHandler(SqliteWriteContext writer)
    : QueryHandler<BlockVersionQuery, string>
{
    /// <inheritdoc />
    protected override string Execute(BlockVersionQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
            return (string)writer.Execution.Runs.GetVersionById(run)!;
    }
}

internal sealed record SetReplyCommand(
    string Run,
    string Visit,
    string? Outcome)
    : ICommand<int>;

internal sealed class SetReplyHandler(SqliteBlockState ledger)
    : CommandHandler<SetReplyCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(SetReplyCommand message)
    {
        return ledger.SetReplyCore(message.Run, message.Visit, message.Outcome);
    }
}

internal sealed record AssignTypedVariableCommand(
    string Run,
    string Visit,
    WorkflowVariable Variable,
    JsonElement Operand,
    bool Add)
    : ICommand<string>;

internal sealed class AssignTypedVariableHandler(
    SqliteSessions Sessions,
    SqliteWriteContext writer,
    Catalog Catalog,
    SqliteBlockState ledger)
    : CommandHandler<AssignTypedVariableCommand, string>
{
    /// <inheritdoc />
    protected override string Execute(AssignTypedVariableCommand message)
    {
        string run = message.Run;
        WorkflowVariable variable = message.Variable;
        JsonElement operand = message.Operand;
        if (ledger.PriorMutation(run, message.Visit, variable.Key) is string prior)
            return prior;
        string context = Sessions.ContextId(run);
        bool scoped =
        variable.Scope == "session"
        && writer.Context.Contexts.HasId(context) != null;
        ValueSchema schema = ValueSchema.Compile(variable.Schema);
        if (message.Add)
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
            message.Visit,
            variable.Key,
            output);
        return output;
    }
}

internal sealed record PutBlockValueCommand(
    string Run,
    string Key,
    string Value)
    : ICommand<int>;

internal sealed class PutBlockValueHandler(
    SqliteWriteContext writer,
    Catalog Catalog)
    : CommandHandler<PutBlockValueCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(PutBlockValueCommand message)
    {
        int count = writer.Execution.BlockValues.InsertPutBlockValue(
                        message.Run,
                        message.Key,
                        Catalog.Secrets.Redact(
                            message.Value));
        if (message.Key is "reply.outcome" or "reply.operation")
            writer.ChildProjectionChanged(message.Run);
        return count;
    }
}

internal sealed record BlockValueQuery(string Run, string Name)
    : IQuery<string?>;

internal sealed class BlockValueHandler(
    SqliteWriteContext writer,
    Catalog Catalog,
    SqliteSessions Sessions,
    SqliteBlockState ledger)
    : QueryHandler<BlockValueQuery, string?>
{
    /// <inheritdoc />
    protected override string? Execute(BlockValueQuery message)
    {
        string run = message.Run;
        string name = message.Name;
        lock (writer.Sync)
        {
            if (name == "input")
            {
                if (Catalog.DesignFor(ledger.BlockVersion(run))?.Callable is not { } callable)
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
}

internal sealed record BlockEventCommand(
    string Run,
    string Visit,
    string Type,
    object Data)
    : ICommand<int>;

internal sealed class BlockEventHandler(
    SqliteWriteContext writer,
    SqliteBlockState ledger)
    : CommandHandler<BlockEventCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(BlockEventCommand message)
    {
        ledger.Records.RecordOccurrenceSemantics(
            message.Run,
            message.Visit,
            message.Type,
            message.Data);
        writer.Changed(message.Run);
        return 0;
    }
}

internal sealed record StageQuestionCommand(
    string Run,
    string Visit,
    string Block,
    string Kind,
    string Title,
    string Description,
    string[] Choices)
    : ICommand<int>;

internal sealed class StageQuestionHandler(SqliteWriteContext writer)
    : CommandHandler<StageQuestionCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(StageQuestionCommand message)
    {
        return writer.Execution.BlockQuestions.InsertStageQuestion(
            message.Visit,
            message.Run,
            message.Block,
            message.Kind switch
            {
                "Text input" => "text",
                "Confirmation" => "confirm",
                _ => "choice",
            },
            message.Title,
            message.Description,
            JsonSerializer.Serialize(message.Choices),
            Now(),
            DateTimeOffset.UtcNow.AddHours(1).ToString("O"));
    }
}

internal sealed record QuestionAnswerQuery(string Visit)
    : IQuery<string>;

internal sealed class QuestionAnswerHandler(SqliteWriteContext writer)
    : QueryHandler<QuestionAnswerQuery, string>
{
    /// <inheritdoc />
    protected override string Execute(QuestionAnswerQuery message)
    {
        string visit = message.Visit;
        lock (writer.Sync)
            return writer.Execution.BlockQuestions.ReadQuestionAnswer(visit) as string
                ?? throw new InvalidDataException("pending_answer");
    }
}

internal sealed record ResolvedVisitQuery(
    string Run,
    IEnumerable<string> Visits)
    : IQuery<string?>;

internal sealed class ResolvedVisitHandler(
    SqliteWriteContext writer,
    SqliteBlockState ledger)
    : QueryHandler<ResolvedVisitQuery, string?>
{
    /// <inheritdoc />
    protected override string? Execute(ResolvedVisitQuery message)
    {
        lock (writer.Sync)
            return message.Visits.FirstOrDefault(
                v => ledger.Calls.Ready(message.Run, v) ||
                writer.Execution.BlockQuestions.ReadResolvedVisit(v, message.Run) != null);
    }
}

internal sealed record HaveQuestionsQuery(
    string Run,
    IEnumerable<string> Visits)
    : IQuery<bool>;

internal sealed class HaveQuestionsHandler(
    SqliteWriteContext writer,
    SqliteBlockState ledger)
    : QueryHandler<HaveQuestionsQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(HaveQuestionsQuery message)
    {
        lock (writer.Sync)
            return message.Visits.All(
                v => ledger.Calls.Waiting(message.Run, v) ||
                writer.Execution.BlockQuestions.ReadHaveQuestions(message.Run, v) != null);
    }
}

internal sealed record WaitQuestionsCommand(
    Run Run,
    IEnumerable<string> Visits,
    bool Quiescent)
    : ICommand<int>;

internal sealed class WaitQuestionsHandler(
    SqliteWriteContext writer,
    SqliteBlockState ledger)
    : CommandHandler<WaitQuestionsCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(WaitQuestionsCommand message)
    {
        Run run = message.Run;
        IEnumerable<string> visits = message.Visits;
        if (ledger.Runs.IsCancelling(run.RunId))
            return 0;
        // A native completion may commit after this dispatcher's state read.
        // Preserve its durable wakeup; the next dispatch reconciles the fresh checkpoint.
        if (run.State == "running"
            && writer.Execution.Runs.GetStateById(run.RunId) is string current && current ==
                "resuming")
            return 0;
        if (message.Quiescent)
            writer.Execution.Runs.MarkQuiet(run.RunId);
        else
            writer.Execution.Runs.ClearQuiet(run.RunId);
        ledger.Calls.ArmCalls(run.RunId, visits);
        foreach (string v in visits)
            if (
                writer.Execution.BlockQuestions.UpdateWaitQuestions(v, run.RunId) > 0
            )
                writer.DescendantProjectionChanged(run.RunId);
        ledger.Runs.Change(
            run.RunId,
            ledger.ResolvedVisit(run.RunId, visits) == null ? "suspended" : "resuming");
        return 0;
    }
}
