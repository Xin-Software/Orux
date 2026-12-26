using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ToolCommands
{
    internal bool OperationAdmitted(string run) => Calls.InvocationPolicyCurrent(run) &&
        OperationScope.CanAdmit(
            run,
            writer.Execution.Runs.GetStateById(run) as string);

    /// <summary>Gets the active execution preview store.</summary>
    public ExecutionPreviews Previews => Catalog.Previews;

    /// <summary>Returns the workspace key for a run.</summary>
    public string Workspace(string run)
    {
        lock (writer.Sync)
            return (string)
                writer.Execution.Runs.ReadWorkspace(run)!;
    }

    /// <summary>Returns the selected workspace after checking access and revision.</summary>
    public string SelectedWorkspace(string run, bool write)
    {
        lock (writer.Sync)
        {
            var association =
                writer.Execution.Runs.SelectedWorkspace(Sessions.SessionRun(run)).Select(row => new
                {
                    Id = row.Workspace,
                    Revision = row.Revision,
                    Holder = row.Holder,
                    Environment = row.Environment,
                }).SingleOrDefault()
                    ?? throw new InvalidOperationException("workspace_required");
            if (association.Holder != Calls.TraceParent(run).Root)
                throw new InvalidOperationException("workspace_checkout_required");
            if (Catalog.Access.Find("workspace", association.Id)?.Revision != association.Revision)
                throw new InvalidOperationException("workspace_revision_changed");
            DemandResource(run, "workspace", association.Id);
            if (write)
            {
                if (Sessions.DelegatedReadOnly(run) || association.Environment is string environment
                    && Catalog.Access.Find("environment", environment)?.Capabilities
                        is not EnvironmentPolicy { Access: "write" })
                    throw new InvalidOperationException("workspace_read_only");
                DemandResource(run, "workspace-write", association.Id);
            }
            return association.Id;
        }
    }

    /// <summary>Admits a local tool call for a run.</summary>
    public string BeginLocalCall(string run, string? toolName = null) => writer.Write(
        () => AdmitLocalCall(run, toolName));

    private string AdmitLocalCall(string run, string? toolName)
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
            services.Commitments.SelectForecastCall(run, call);
        writer.Changed(run);
        return call;
    }

    /// <summary>Records that a local tool call is being dispatched.</summary>
    public void LocalIntent(string run, string call) => writer.Write(
        () => DispatchLocalCall(run, call));

    private int DispatchLocalCall(string run, string call)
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
        object? evidence = null) => writer.Write(
            () =>
    {
        JsonElement? original = captureEvidence && evidence != null
        ? JsonSerializer.SerializeToElement(evidence, JsonSerializerOptions.Web)
        : (JsonElement?)null;
        CapturedEvidence captured = EvidenceCapture.Capture(
            captureEvidence,
            Catalog.Secrets,
            original);
        writer.Dispatch.LocalCalls.UpdateEndLocalCall(
            run,
            call,
            completed,
            Now(),
            captured.Body,
            captured.Availability);
        writer.Changed(run);
        return 0;
    });

    /// <summary>Reserves workspace write capacity and dispatches the local operation.</summary>
    public void ReserveWorkspaceWrite(
        string run,
        string call,
        string workspace,
        int bytes) => writer.Write(
            () =>
    {
        if (SelectedWorkspace(run, true) != workspace || bytes is < 0 or > 8192)
            throw new InvalidOperationException("workspace_write_denied");
        writer.Session.WorkspaceUsage.InsertReserveWorkspaceWrite(workspace);
        if (writer.Session.WorkspaceUsage.UpdateReserveWorkspaceWrite(workspace, bytes) != 1)
            throw new InvalidOperationException("workspace_write_quota");
        return DispatchLocalCall(run, call);
    });

    /// <summary>Checks whether an unfinished local operation has uncertain effects.</summary>
    public bool LocalUncertain(string run)
    {
        lock (writer.Sync)
            return writer.Dispatch.LocalIntents.ReadLocalUncertain(run) != null;
    }

    string? IToolOperations.WorkspaceDirectory(string run) => Sessions.WorkspaceDirectory(run);

    private IBrainGuidance Guidance => Brain;
    string? IBrainGuidance.InstructionsFor(string run) => Guidance.InstructionsFor(run);
    IRegisteredTool? IBrainGuidance.ShellFor(string run) => Guidance.ShellFor(run);
    string? IBrainGuidance.EffortFor(string run) => Guidance.EffortFor(run);
    bool IBrainGuidance.ToolBudgetSpent(string run) => Guidance.ToolBudgetSpent(run);
    void IBrainGuidance.RequireToolCapacity(string run, int count) =>
        Guidance.RequireToolCapacity(run, count);
    bool IBrainGuidance.RestrictedIntegration(string run) => Guidance.RestrictedIntegration(run);
    bool IBrainGuidance.AllowsDelegation(string run) => Guidance.AllowsDelegation(run);
}
