using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerToolOperations
{
    /// <summary>Gets the active execution preview store.</summary>
    public ExecutionPreviews Previews => Catalog.Previews;

    /// <summary>Returns the workspace key for a run.</summary>
    public string Workspace(string run) =>
        queries.Get<WorkspaceQuery, string>(
            new WorkspaceQuery(run)).Require();

    /// <summary>Returns the selected workspace after checking access and revision.</summary>
    public string SelectedWorkspace(string run, bool write) =>
        resourceAccess.SelectedWorkspace(run, write);

    /// <summary>Admits a local tool call for a run.</summary>
    public string BeginLocalCall(string run, string? toolName = null) =>
        commands.Send<BeginLocalCallCommand, string>(
            new BeginLocalCallCommand(run, toolName)).Require();

    /// <summary>Records that a local tool call is being dispatched.</summary>
    public void LocalIntent(string run, string call) =>
        _ = commands.Send<LocalIntentCommand, int>(
            new LocalIntentCommand(run, call)).Require();

    /// <summary>Settles a local tool call and records permitted evidence.</summary>
    public void EndLocalCall(
        string run,
        string call,
        bool completed,
        object? evidence = null) => _ = commands.Send<EndLocalCallCommand, int>(
            new EndLocalCallCommand(run, call, completed, evidence)).Require();

    /// <summary>Reserves workspace write capacity and dispatches the local operation.</summary>
    public void ReserveWorkspaceWrite(
        string run,
        string call,
        string workspace,
        int bytes) => _ = commands.Send<ReserveWorkspaceWriteCommand, int>(
            new ReserveWorkspaceWriteCommand(run, call, workspace, bytes)).Require();

    /// <summary>Checks whether an unfinished local operation has uncertain effects.</summary>
    public bool LocalUncertain(string run) =>
        queries.Get<LocalUncertainQuery, bool>(
            new LocalUncertainQuery(run)).Require();

    string? IToolOperations.WorkspaceDirectory(string run) => Sessions.WorkspaceDirectory(run);

    string? IBrainGuidance.InstructionsFor(string run) => Guidance.InstructionsFor(run);
    IRegisteredTool? IBrainGuidance.ShellFor(string run) => Guidance.ShellFor(run);
    string? IBrainGuidance.EffortFor(string run) => Guidance.EffortFor(run);
    bool IBrainGuidance.ToolBudgetSpent(string run) => Guidance.ToolBudgetSpent(run);
    void IBrainGuidance.RequireToolCapacity(string run, int count) =>
        Guidance.RequireToolCapacity(run, count);
    bool IBrainGuidance.RestrictedIntegration(string run) => Guidance.RestrictedIntegration(run);
    bool IBrainGuidance.AllowsDelegation(string run) => Guidance.AllowsDelegation(run);
}
