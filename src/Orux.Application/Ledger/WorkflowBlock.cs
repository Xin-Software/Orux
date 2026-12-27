using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

/// <summary>Provides ledger block state operations.</summary>
public sealed partial class LedgerBlockState
{
    /// <summary>Cancels pending interactions and child invocations for an activity visit.</summary>
    public void CancelVisit(string run, string visit) =>
        _ = writer.Commands.Send<CancelVisitCommand, int>(
            new CancelVisitCommand(run, visit)).Require();

    /// <summary>Gets the workflow version used by the run.</summary>
    public string BlockVersion(string run) =>
        writer.Queries.Get<BlockVersionQuery, string>(
            new BlockVersionQuery(run)).Require();

    /// <summary>Records the visit and optional outcome that replied to the invocation.</summary>
    public void SetReply(string run, string visit, string? outcome = null) =>
        _ = writer.Commands.Send<SetReplyCommand, int>(
            new SetReplyCommand(run, visit, outcome)).Require();

    internal int SetReplyCore(string run, string visit, string? outcome)
    {
        var reply = new WorkflowReply(run, visit, outcome);
        if (writer.Execution.LoadReply(run) is { } prior)
            reply.ValidateReplay(prior);
        else
            writer.Execution.SaveReply(reply);
        writer.ChildProjectionChanged(run);
        return 0;
    }

    internal string? PriorMutation(string run, string visit, string key)
    {
        // Empty text cannot encode a JSON value. A retired receipt still prevents replay.
        return writer.Execution.PriorMutation(run, visit)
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
            new AssignTypedVariableCommand(run, visit, variable, operand, add)).Require();

    /// <summary>Stores a named block value for the run.</summary>
    public void PutBlockValue(string run, string key, string value) =>
        _ = writer.Commands.Send<PutBlockValueCommand, int>(
            new PutBlockValueCommand(run, key, value)).Require();

    /// <summary>Reads a named block value from the run.</summary>
    public string? BlockValue(string run, string name) =>
        writer.Queries.Get<BlockValueQuery, string?>(
            new BlockValueQuery(run, name)).Require();

    /// <summary>Appends a workflow activity event.</summary>
    public void BlockEvent(string run, string block, string visit, string type, object data) =>
        _ = writer.Commands.Send<BlockEventCommand, int>(
            new BlockEventCommand(run, visit, type, data)).Require();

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
            new(run, visit, block, kind, title, description, choices)).Require();

    /// <summary>Reads the recorded answer for an interaction.</summary>
    public string QuestionAnswer(string visit) =>
        writer.Queries.Get<QuestionAnswerQuery, string>(
            new QuestionAnswerQuery(visit)).Require();

    /// <summary>Finds the first visit whose result or question is ready.</summary>
    public string? ResolvedVisit(string run, IEnumerable<string> visits) =>
        writer.Queries.Get<ResolvedVisitQuery, string?>(
            new ResolvedVisitQuery(run, visits)).Require();

    /// <summary>Checks whether each visit has an interaction or a waiting condition.</summary>
    public bool HaveQuestions(string run, IEnumerable<string> visits) =>
        writer.Queries.Get<HaveQuestionsQuery, bool>(
            new HaveQuestionsQuery(run, visits)).Require();

    /// <summary>Publishes staged interactions and updates the run state.</summary>
    public void WaitQuestions(Run run, IEnumerable<string> visits, bool quiescent = false) =>
        _ = writer.Commands.Send<WaitQuestionsCommand, int>(
            new WaitQuestionsCommand(run, visits, quiescent)).Require();

    internal List<Decision> Questions(string owner, string? id, string? run) =>
        writer.Execution.Questions(owner, id, run).Select(r => new Decision(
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
