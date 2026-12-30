using System.Text.Json;

namespace Orux.Application.Ports;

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
