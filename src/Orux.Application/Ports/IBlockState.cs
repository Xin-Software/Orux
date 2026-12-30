using System.Text.Json;

namespace Orux.Application.Ports;

/// <summary>Stores workflow values, visit evidence, and pending questions.</summary>
public interface IBlockState
{
    /// <summary>Reconciles branch state and returns any session conflict.</summary>
    string? SessionBoundary(string run, string block, string? winner = null);

    /// <summary>Gets the workflow revision pinned to the run.</summary>
    string BlockVersion(string run);

    /// <summary>Cancels the given visit.</summary>
    void CancelVisit(string run, string visit);

    /// <summary>Starts a visit and returns its occurrence number.</summary>
    int BeginVisit(string run, string visit, WorkflowRow row);

    /// <summary>Reads a workflow value by name for the run.</summary>
    string? BlockValue(string run, string name);

    /// <summary>Records an event for a block visit.</summary>
    void BlockEvent(string run, string block, string visit, string type, object data);

    /// <summary>Records an unsuccessful operational result and its origin.</summary>
    void RecordOperationalResult(
        string run,
        string visit,
        UnsuccessfulCase resultCase,
        bool produced,
        OperationalOrigin origin);

    /// <summary>Stages a question with its description and choices for a visit.</summary>
    void StageQuestion(
        string run,
        string visit,
        string block,
        string kind,
        string title,
        string description,
        string[] choices);

    /// <summary>Assigns or adds a typed value to a workflow variable.</summary>
    string AssignTypedVariable(
        string run,
        string visit,
        WorkflowVariable variable,
        JsonElement operand,
        bool add);

    /// <summary>Stores a workflow value by key.</summary>
    void PutBlockValue(string run, string key, string value);

    /// <summary>Records the input supplied to a visit.</summary>
    void VisitInput(string visit, string field, string value);

    /// <summary>Records a visit’s output and the port that produced it.</summary>
    void VisitOutput(
        string visit,
        string output,
        string port = "result",
        string resultCase = "success");

    /// <summary>Commits successful output, route decisions and grants together.</summary>
    void RouteVisit(
        string run,
        string visit,
        WorkflowRow row,
        JsonElement output,
        WorkflowRoute[] routes);

    /// <summary>Records the reply and optional outcome selected by a visit.</summary>
    void SetReply(string run, string visit, string? outcome = null);

    /// <summary>Routes output and inherited grants to the target block.</summary>
    void RouteInput(
        string run,
        string source,
        string target,
        string value,
        string[]? grants,
        bool persistValue = true);

    /// <summary>Gets the answer to a resolved question.</summary>
    string QuestionAnswer(string visit);

    /// <summary>Indicates whether every listed visit has a pending question or wait.</summary>
    bool HaveQuestions(string run, IEnumerable<string> visits);

    /// <summary>Finds the first listed visit ready to resume.</summary>
    string? ResolvedVisit(string run, IEnumerable<string> visits);

    /// <summary>Records that the run is waiting for the listed visits.</summary>
    void WaitQuestions(Run run, IEnumerable<string> visits, bool quiescent = false);
}
