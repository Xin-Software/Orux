using System.Text.Json;

namespace Orux.Core;

// Only the failed transaction rolled back. The dispatcher must still check other effects.
/// <summary>Identifies a write known to have rolled back before commit.</summary>
public sealed class WriteRolledBackException(Exception cause)
    : Exception("The workflow write rolled back.", cause);

/// <summary>Queries and cancels runs for an owner.</summary>
public interface IRunAdmission
{
    /// <summary>Gets the catalog used to validate submissions.</summary>
    Catalog Catalog { get; }

    /// <summary>Finds the earlier run for a matching submission key and fingerprint.</summary>
    Run? Prior(string owner, string key, string fingerprint);

    /// <summary>Gets a session owned by the caller.</summary>
    RunSession Session(string owner, string id);

    /// <summary>Gets the default session identifier for the owner.</summary>
    string? Default(string owner);

    /// <summary>Gets a run owned by the caller.</summary>
    Run Get(string owner, string id);

    /// <summary>Lists the runs owned by the caller.</summary>
    List<Run> List(string owner);

    /// <summary>Requests cancellation of a run owned by the caller.</summary>
    Run Cancel(string owner, string id);
}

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

/// <summary>Combines both contracts for callers that coordinate session operations.</summary>
public interface ISessionStore : ISessionQueries, ISessionCommands
{
}

/// <summary>A text or structured part of a prompt or model response.</summary>
/// <param name="Role">The role associated with the part.</param>
/// <param name="Text">The text of the part.</param>
/// <param name="Data">Optional structured content associated with the text.</param>
public sealed record PromptPart(string Role, string Text, JsonElement? Data = null);

/// <summary>Tracks execution limits, model attempts, and resource use.</summary>
public interface IResourceAccounting
{
    /// <summary>Gets the limits used to govern execution.</summary>
    ExecutionLimits Limits { get; }

    /// <summary>Records the diagnostic reason associated with a run.</summary>
    void SetReason(string run, string reason);

    /// <summary>Records a rejected request without creating a provider charge.</summary>
    void RecordRefusal(string run, string reason, int limit, int requested, string unit) =>
        SetReason(run, reason);

    /// <summary>Records the prompt parts returned by a model attempt.</summary>
    void RecordModelResponse(string run, string attempt, IReadOnlyList<PromptPart> response);

    /// <summary>
    /// Records the number of omitted messages and the size change during compaction.
    /// </summary>
    void RecordCompaction(string run, int omittedMessages, int beforeBytes, int afterBytes);

    /// <summary>Gets usage for a run and optionally its descendants.</summary>
    Usage GetUsage(string owner, string run, bool inclusive = true);

    /// <summary>Applies the remaining shared budget and reserves the resulting limit.</summary>
    ModelReservation ReserveModel(
        string run,
        int inputCap,
        OutputLimit output,
        IReadOnlyList<PromptPart>? prompt = null);

    /// <summary>Reserves capacity for a model attempt and returns the attempt identifier.</summary>
    string Reserve(
        string run,
        int inputCap,
        int outputCap,
        int? estimatedBytes = null,
        IReadOnlyList<PromptPart>? prompt = null);

    /// <summary>Settles a provider response with optional cache write accounting.</summary>
    bool SettleReported(
        string run,
        string attempt,
        long? input,
        long? output,
        long? cached,
        long? reasoning,
        double? elapsedMs,
        string? finish,
        bool estimatedInput,
        CacheWrites? writes) => Settle(
        run,
        attempt,
        input,
        output,
        cached,
        reasoning,
        elapsedMs,
        finish,
        estimatedInput);

    /// <summary>
    /// Settles a reserved attempt using the available usage and outcome information.
    /// </summary>
    bool Settle(
        string run,
        string attempt,
        long? input,
        long? output,
        long? cached = null,
        long? reasoning = null,
        double? elapsedMs = null,
        string? finish = null,
        bool estimatedInput = false);
}

/// <summary>Queries and resolves human decisions requested by workflows.</summary>
public interface IHumanInteractions
{
    /// <summary>Lists decisions matching the supplied owner, identifier, and run filters.</summary>
    List<Decision> Interactions(string owner, string? id = null, string? run = null);

    /// <summary>Records the response for a specific decision revision.</summary>
    Decision Respond(
        string owner,
        string id,
        string response,
        long revision,
        string key);
}

/// <summary>Reads published definitions and saved workflow drafts.</summary>
public interface IWorkflowQueries
{
    /// <summary>Lists recorded workflow files.</summary>
    List<WorkflowFileReference> Files();

    /// <summary>Lists revisions referenced by callable workflows.</summary>
    List<string> CallableRevisions();

    /// <summary>Reads the source body for a workflow revision.</summary>
    string? RevisionBody(string version);

    /// <summary>Indicates whether the workflow is published at the given revision.</summary>
    bool IsPublished(string id, string version);

    /// <summary>Lists workflow identifiers with saved drafts.</summary>
    List<string> DraftIds();

    /// <summary>Lists the stored revisions of a workflow.</summary>
    List<string> HistoryVersions(string id);

    /// <summary>Loads the saved draft for a workflow.</summary>
    WorkflowDraft? Draft(string id);
}

/// <summary>Changes workflow drafts, file registrations and published revisions.</summary>
public interface IWorkflowCommands
{
    /// <summary>Publishes the given workflow draft.</summary>
    WorkflowDraft PublishDraft(DefinitionFile file, WorkflowDraft draft);

    /// <summary>Records a workflow file and its publication status.</summary>
    void RecordDefinition(DefinitionFile file, bool published);

    /// <summary>Removes the workflow’s file registration.</summary>
    void RemoveFile(string id);

    /// <summary>Discards the draft at the expected revision.</summary>
    void DiscardDraft(string id, long revision);

    /// <summary>Saves a draft against the expected revision and optional published basis.</summary>
    WorkflowDraft SaveDraft(string id, long expected, string? basis, JsonElement design);
}

/// <summary>Combines both roles for callers that coordinate workflow publication.</summary>
public interface IWorkflowDefinitions : IWorkflowQueries, IWorkflowCommands
{
}

/// <summary>Claims and observes runs during dispatch and recovery.</summary>
public interface IRunDispatch
{
    /// <summary>Gets the invocation origin used to trace the run.</summary>
    InvocationOrigin TraceParent(string run);

    /// <summary>Calculates how much time the run has left under its age limit.</summary>
    TimeSpan RemainingAge(Run run);

    /// <summary>
    /// Indicates whether recorded execution evidence leaves the result uncertain.
    /// </summary>
    bool Ambiguous(string run);

    /// <summary>Indicates whether the visit has unsettled execution evidence.</summary>
    bool OperationUncertain(string run, string visit);

    /// <summary>Indicates whether cancellation has been requested for the run.</summary>
    bool IsCancelling(string run);

    /// <summary>Marks a run for resumption after an operation.</summary>
    void ResumeOperation(string run);

    /// <summary>Lists suspended runs.</summary>
    List<Run> Suspended();

    /// <summary>Lists runs still marked running when recovery begins.</summary>
    List<Run> RunningRecoveries();

    /// <summary>Indicates whether the run matches the current execution policy.</summary>
    bool PolicyCurrent(Run run);

    /// <summary>Records a run state observed by the dispatcher.</summary>
    void Observe(Run run, string state, JsonElement? result = null);

    /// <summary>Claims the next runnable run and its prompt, when available.</summary>
    (Run Run, string Prompt)? Next();
    /// <summary>Reserves one worker for work outside delegated execution trees.</summary>
    (Run Run, string Prompt)? NextForeground() => Next();

    /// <summary>Waits until the dispatcher is signalled that work is available.</summary>
    Task WaitForWork(CancellationToken token);

    /// <summary>Releases the dispatch claim for a run.</summary>
    void Release(string run);

    /// <summary>Indicates whether any model attempts have been recorded for the run.</summary>
    bool HasAttempts(string run);

    /// <summary>Indicates whether the run recorded an external execution intent.</summary>
    bool HasExternalIntent(string run);

    /// <summary>Indicates whether a local call or intent has an uncertain outcome.</summary>
    bool LocalUncertain(string run);

    /// <summary>Indicates whether any model attempt is unsettled.</summary>
    bool HasOpenAttempt(string run);

    /// <summary>Determines the outcome to record when cancellation completes.</summary>
    string CancellationOutcome(string run);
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
