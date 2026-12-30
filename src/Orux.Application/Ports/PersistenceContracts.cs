using System.Text.Json;

namespace Orux.Application.Ports;

// Only the failed transaction rolled back. The dispatcher must still check other effects.
/// <summary>Identifies a write known to have rolled back before commit.</summary>
public sealed class WriteRolledBackException(Exception cause)
    : Exception("The workflow write rolled back.", cause);

/// <summary>Reads session state and agent checkpoints.</summary>
public interface ISessionQueries
{
    /// <summary>Indicates whether the run can use the given model alias.</summary>
    bool AllowsModel(string run, string alias);

    /// <summary>Gets the default session identifier for the owner.</summary>
    string? Default(string owner);

    /// <summary>Lists sessions owned by the caller.</summary>
    List<RunSession> Sessions(string owner);

    /// <summary>Gets a session owned by the caller.</summary>
    RunSession Session(string owner, string id);

    /// <summary>Loads a checkpoint with the expected model binding.</summary>
    string? Checkpoint(string run, string activity, string binding);
}

/// <summary>Creates sessions and stages checkpoints.</summary>
public interface ISessionCommands
{
    /// <summary>Creates a session for a workflow or a selected draft.</summary>
    RunSession CreateSession(
        string owner,
        string workflow,
        string? draftVersion = null,
        string? workspaceId = null,
        string? environmentId = null);

    /// <summary>Stages a checkpoint for the activity and its model binding.</summary>
    void StageCheckpoint(string run, string activity, string binding, string value);
}

/// <summary>A text or structured part of a prompt or model response.</summary>
/// <param name="Role">The role associated with the part.</param>
/// <param name="Text">The text of the part.</param>
/// <param name="Data">Optional structured content associated with the text.</param>
public sealed record PromptPart(string Role, string Text, JsonElement? Data = null);

/// <summary>Waits for a dispatch signal without holding a database transaction.</summary>
public interface IRunWake
{
    /// <summary>Waits for work or a periodic poll.</summary>
    Task WaitForWork(CancellationToken token);
}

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

/// <summary>Authorizes and records resources used by runs.</summary>
public interface IResourceUse
{
    /// <summary>Requires permission for the run to use a resource.</summary>
    void DemandResource(string run, string type, string id);

    /// <summary>Records that resource selection used a fallback.</summary>
    void RecordSelectionFallback(string run);

    /// <summary>Records the resource used by the run.</summary>
    void RecordResource(string run, Resource resource);
}

/// <summary>Supports approval, workspace access, and evidence for tool calls.</summary>
public interface IToolOperations : IResourceUse
{
    /// <summary>Gets the optional shell request endpoint.</summary>
    ICommandRequests? Requests => null;
    /// <summary>Gets the optional credential issuer for local commands.</summary>
    ICommandCredentials? Credentials => null;
    /// <summary>Gets the workspace path for a run.</summary>
    string Workspace(string run);
    /// <summary>Lists the tool contracts available to the run.</summary>
    object AssignedContracts(string run);
    /// <summary>Resolves the environment and access for a run.</summary>
    EnvironmentAccess SelectedEnvironment(string run);
    /// <summary>Gets the directory that the parent delegated.</summary>
    string? WorkspaceDirectory(string run);

    /// <summary>Gets the selected workspace for the requested access mode.</summary>
    string SelectedWorkspace(string run, bool write);

    /// <summary>Gets the execution preview service.</summary>
    ExecutionPreviews Previews { get; }

    /// <summary>Stages approval for a tool call and its arguments.</summary>
    void StageToolApproval(
        string run,
        string visit,
        string block,
        Resource tool,
        JsonElement arguments,
        string? operationId = null);

    /// <summary>Consumes matching approval when the tool call begins.</summary>
    void ConsumeToolApproval(string run, string call, Resource tool, JsonElement arguments);

    /// <summary>Starts a local tool call and returns its identifier.</summary>
    string BeginLocalCall(string run, string? toolName = null);
    /// <summary>Checks completed Shell commands before resuming a budget wait.</summary>
    string BeginCommand(string run, string command) => BeginLocalCall(run, BuiltInTools.Shell);
    /// <summary>Records the process outcome for a local call.</summary>
    void SettleProcess(
        string run,
        string call,
        EnvironmentAccess access,
        int? exitCode,
        string? error);

    /// <summary>Records intent to execute the local tool call.</summary>
    void LocalIntent(string run, string call);

    /// <summary>Records whether a local call completed and stores any evidence.</summary>
    void EndLocalCall(string run, string call, bool completed, object? evidence = null);

    /// <summary>Reads a tool artifact beginning at the requested offset.</summary>
    string ReadToolArtifact(string run, string id, int offset);

    /// <summary>Stores a tool artifact and returns its identifier.</summary>
    string StoreToolArtifact(string run, string call, string text);

    /// <summary>Reserves the requested workspace write capacity for a tool call.</summary>
    void ReserveWorkspaceWrite(string run, string call, string workspace, int bytes);

    /// <summary>Gets the name of the service handling the run.</summary>
    string ServiceName(string run);
}

// A single ordinary worker still owns maintenance and foreground dispatch.
// Only the independent Discovery tree may use the additional read-only worker.
/// <summary>Defines the contract for discovery dispatch.</summary>
public interface IDiscoveryDispatch
{
    /// <summary>Waits for discovery work.</summary>
    Task WaitForDiscovery(CancellationToken token);
    /// <summary>Finds the next discovery run.</summary>
    (Run Run, string Prompt)? NextDiscoveryRun(bool discovery);
}
