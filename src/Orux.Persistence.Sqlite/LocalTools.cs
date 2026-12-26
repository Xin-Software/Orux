using Orux.Application;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteToolOperations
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

internal sealed record WorkspaceQuery(string Run)
    : IQuery<string>;

internal sealed class WorkspaceHandler(SqliteWriteContext writer)
    : QueryHandler<WorkspaceQuery, string>
{
    /// <inheritdoc />
    protected override string Execute(WorkspaceQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
            return (string)
                writer.Execution.Runs.ReadWorkspace(run)!;
    }
}

internal sealed record SelectedWorkspaceQuery(string Run, bool Write)
    : IQuery<string>;

internal sealed class SelectedWorkspaceHandler(
    SqliteWriteContext writer,
    SqliteSessions Sessions,
    Catalog Catalog,
    SqliteToolOperations ledger)
    : QueryHandler<SelectedWorkspaceQuery, string>
{
    /// <inheritdoc />
    protected override string Execute(SelectedWorkspaceQuery message)
    {
        string run = message.Run;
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
            if (association.Holder != ledger.Calls.TraceParent(run).Root)
                throw new InvalidOperationException("workspace_checkout_required");
            if (Catalog.Access.Find("workspace", association.Id)?.Revision != association.Revision)
                throw new InvalidOperationException("workspace_revision_changed");
            ledger.DemandResource(run, "workspace", association.Id);
            if (message.Write)
            {
                if (Sessions.DelegatedReadOnly(run) || association.Environment is string environment
                    && Catalog.Access.Find("environment", environment)?.Capabilities
                        is not EnvironmentPolicy { Access: "write" })
                    throw new InvalidOperationException("workspace_read_only");
                ledger.DemandResource(run, "workspace-write", association.Id);
            }
            return association.Id;
        }
    }
}

internal sealed record BeginLocalCallCommand(string Run, string? ToolName)
    : ICommand<string>;

internal sealed class BeginLocalCallHandler(SqliteToolOperations ledger)
    : CommandHandler<BeginLocalCallCommand, string>
{
    /// <inheritdoc />
    protected override string Execute(BeginLocalCallCommand message)
    {
        return ledger.AdmitLocalCall(message.Run, message.ToolName);
    }
}

internal sealed record LocalIntentCommand(string Run, string Call)
    : ICommand<int>;

internal sealed class LocalIntentHandler(SqliteToolOperations ledger)
    : CommandHandler<LocalIntentCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(LocalIntentCommand message)
    {
        return ledger.DispatchLocalCall(message.Run, message.Call);
    }
}

internal sealed record EndLocalCallCommand(
    string Run,
    string Call,
    bool Completed,
    object? Evidence)
    : ICommand<int>;

internal sealed class EndLocalCallHandler(
    EvidencePolicy evidencePolicy,
    Catalog Catalog,
    SqliteWriteContext writer)
    : CommandHandler<EndLocalCallCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(EndLocalCallCommand message)
    {
        JsonElement? original = evidencePolicy.Capture && message.Evidence != null
        ? JsonSerializer.SerializeToElement(message.Evidence, JsonSerializerOptions.Web)
        : (JsonElement?)null;
        CapturedEvidence captured = EvidenceCapture.Capture(
            evidencePolicy.Capture,
            Catalog.Secrets,
            original);
        writer.Dispatch.LocalCalls.UpdateEndLocalCall(
            message.Run,
            message.Call,
            message.Completed,
            Now(),
            captured.Body,
            captured.Availability);
        writer.Changed(message.Run);
        return 0;
    }
}

internal sealed record ReserveWorkspaceWriteCommand(
    string Run,
    string Call,
    string Workspace,
    int Bytes)
    : ICommand<int>;

internal sealed class ReserveWorkspaceWriteHandler(
    SqliteWriteContext writer,
    SqliteToolOperations ledger)
    : CommandHandler<ReserveWorkspaceWriteCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ReserveWorkspaceWriteCommand message)
    {
        string workspace = message.Workspace;
        if (ledger.SelectedWorkspace(
            message.Run,
            true) != workspace || message.Bytes is < 0 or > 8192)
            throw new InvalidOperationException("workspace_write_denied");
        writer.Session.WorkspaceUsage.InsertReserveWorkspaceWrite(workspace);
        if (writer.Session.WorkspaceUsage.UpdateReserveWorkspaceWrite(
            workspace,
            message.Bytes) != 1)
            throw new InvalidOperationException("workspace_write_quota");
        return ledger.DispatchLocalCall(message.Run, message.Call);
    }
}

internal sealed record LocalUncertainQuery(string Run)
    : IQuery<bool>;

internal sealed class LocalUncertainHandler(SqliteWriteContext writer)
    : QueryHandler<LocalUncertainQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(LocalUncertainQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
            return writer.Dispatch.LocalIntents.ReadLocalUncertain(run) != null;
    }
}
