using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerToolOperations
{
    internal bool OperationAdmitted(string run) => Calls.InvocationPolicyCurrent(run) &&
        OperationScope.CanAdmit(
            run,
            writer.Execution.Runs.GetStateById(run) as string);

    /// <summary>Gets the active execution preview store.</summary>
    public ExecutionPreviews Previews => Catalog.Previews;

    /// <summary>Returns the workspace key for a run.</summary>
    public string Workspace(string run) =>
        writer.Queries.Get<WorkspaceQuery, string>(
            new WorkspaceQuery(run)).Value;

    /// <summary>Returns the selected workspace after checking access and revision.</summary>
    public string SelectedWorkspace(string run, bool write) =>
        writer.Queries.Get<SelectedWorkspaceQuery, string>(
            new SelectedWorkspaceQuery(run, write)).Value;

    /// <summary>Admits a local tool call for a run.</summary>
    public string BeginLocalCall(string run, string? toolName = null) =>
        writer.Commands.Send<BeginLocalCallCommand, string>(
            new BeginLocalCallCommand(run, toolName)).Value;

    internal string AdmitLocalCall(string run, string? toolName)
    {
        if (!OperationAdmitted(run) ||
            Calls.TreeToolAdmissions(run) >= Limits.Tools)
            throw new InvalidOperationException("tool_limit");
        string call = Guid.NewGuid().ToString("N");
        (string Run, string Block, string Visit)? occurrence = Catalog.CurrentBlock.Value;
        writer.Dispatch.LocalCalls.InsertAdmitLocalCall(
            call,
            run,
            occurrence?.Run == run ? occurrence?.Visit : null,
            toolName,
            Now());
        if (toolName == BuiltInTools.Shell)
            PromiseLedger.SelectForecastCall(run, call);
        writer.Changed(run);
        return call;
    }

    /// <summary>Records that a local tool call is being dispatched.</summary>
    public void LocalIntent(string run, string call) =>
        _ = writer.Commands.Send<LocalIntentCommand, int>(
            new LocalIntentCommand(run, call)).Value;

    internal int DispatchLocalCall(string run, string call)
    {
        if (!OperationAdmitted(run)
            || writer.Dispatch.LocalCalls.UpdateDispatchLocalCall(run, call) != 1)
            throw new InvalidOperationException("local_operation_uncertain");
        writer.Changed(run);
        return 0;
    }

    /// <summary>Settles a local tool call and records permitted evidence.</summary>
    public void EndLocalCall(
        string run,
        string call,
        bool completed,
        object? evidence = null) => _ = writer.Commands.Send<EndLocalCallCommand, int>(
            new EndLocalCallCommand(run, call, completed, evidence)).Value;

    /// <summary>Reserves workspace write capacity and dispatches the local operation.</summary>
    public void ReserveWorkspaceWrite(
        string run,
        string call,
        string workspace,
        int bytes) => _ = writer.Commands.Send<ReserveWorkspaceWriteCommand, int>(
            new ReserveWorkspaceWriteCommand(run, call, workspace, bytes)).Value;

    /// <summary>Checks whether an unfinished local operation has uncertain effects.</summary>
    public bool LocalUncertain(string run) =>
        writer.Queries.Get<LocalUncertainQuery, bool>(
            new LocalUncertainQuery(run)).Value;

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
