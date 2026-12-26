using static Orux.Persistence.Sqlite.ProcedureAuthority;
using Orux.Application;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainConfiguration;
using static Orux.Persistence.Sqlite.BrainInbox;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ProcedureAuthority
{
    internal sealed record ProcedureBinding(string Version, string GrantId);
    internal const string CreateOperation = "workflow/manage/create";
    internal const string ReviseOperation = "workflow/manage/revise";

    internal Grant? AuthorityFor(string run)
    {
        BrainConfig config = writer.Brain.RequireBrain();
        if (!config.Enabled || config.Procedures is not { } binding
            || binding.Version
                != config.Active.Version || !writer.Queries.Get<GrantCurrentQuery, bool>(
                    new GrantCurrentQuery(binding.GrantId)).Value)
            return null;
        if (writer.Brain.BrainInbox.ReadProcedureAuthority(run, config.Active.SessionId)
            is not string source || !IsOperatorEvent(source))
            return null;
        return Access.ActiveGrant(binding.GrantId);
    }

    internal string? ApprovedGrant(string run, string id, bool create)
    {
        Grant? grant = AuthorityFor(run);
        string operation = create ? CreateOperation : ReviseOperation;
        if (grant == null || !grant.Scopes.Contains(new(operation, id)) || ProtectedWorkflow(id))
            return null;
        return grant.Id;
    }

    internal bool CallableAvailable(string parent, CallableWorkflow target)
    {
        if (Catalog.Available(target))
            return true;
        // The unpublished binding is visible only to this activation while its grant is current.
        return writer.Workflow.ProcedureTrials.CallableAvailable(parent, target.Binding)
            .Select(r => (Grant: r.GrantId, Create: r.Creation)).ToList().Any(
                trial => ApprovedGrant(parent, target.Workflow, trial.Create) == trial.Grant);
    }

    internal bool ProtectedWorkflow(string id) =>
        id == "orux-brain" || Catalog.Builtins.ContainsKey(id)
            || writer.Session.Sessions.ReadProtectedWorkflow(id) != null;

    internal bool Vacant(string id)
    {
        if (!WorkflowDesign.Identifier(id) || ProtectedWorkflow(id))
            return false;
        return !Catalog.Active.ContainsKey(id) && Definitions.Draft(id) == null
            && Definitions.HistoryVersions(id).Count == 0;
    }

    internal object? Offer(GrantScope scope)
    {
        string id = scope.Resource;
        if (scope.Operation == CreateOperation && Vacant(id))
            return new { id, create = true, dataVersion = 2 };
        if (scope.Operation != ReviseOperation || ProtectedWorkflow(id)
            || !Catalog.Active.TryGetValue(id, out string? version))
            return null;
        WorkflowDesign? graph = Catalog.DesignFor(version);
        if (!ManagedPublication.Pure(graph) || Definitions.Draft(id) is not { } draft
            || draft.Basis != version)
            return null;
        // A draft can contain unpublished operator edits. Expose published content only.
        return new
        {
            id,
            published = version,
            revision = draft.Revision,
            dataVersion = 2,
            design = JsonSerializer.SerializeToElement(graph, WorkflowDesign.Json),
        };
    }
}

internal sealed record BindProceduresCommand(
    string Version,
    string? GrantId)
    : ICommand<object>;

internal sealed class BindProceduresHandler(
    SqliteWriteContext writer,
    GrantAuthority Access)
    : CommandHandler<BindProceduresCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(BindProceduresCommand message)
    {
        string version = message.Version;
        string? grantId = message.GrantId;
        BrainConfig config = writer.Brain.RequireBrain();
        if (version != config.Active.Version)
            throw new ApiError(409, "brain_changed");
        if (grantId != null && !Access.ActiveGrant(grantId).Scopes.Any(
            scope => scope.Operation is ReviseOperation or CreateOperation))
            throw new ApiError(403, "forbidden");
        writer.Brain.StoreBrain(
            config with
            {
                Procedures = grantId == null ? null : new ProcedureBinding(version, grantId),
            });
        Access.Audit(null, "brain/authority", grantId);
        return new { version, grantId };
    }
}

internal sealed record ProcedureGrantQuery(
    string Run,
    string Id,
    bool Create)
    : IQuery<string>;

internal sealed class ProcedureGrantHandler(
    SqliteWriteContext writer,
    ProcedureAuthority ledger)
    : QueryHandler<ProcedureGrantQuery, string>
{
    /// <inheritdoc />
    protected override string Execute(ProcedureGrantQuery message)
    {
        lock (writer.Sync)
        {
            return ledger.ApprovedGrant(
                message.Run,
                message.Id,
                message.Create) ?? throw new ApiError(403, "forbidden");
        }
    }
}

internal sealed record PermitTrialCommand(
    string Parent,
    CallableWorkflow Target,
    string Grant,
    bool Create)
    : ICommand<int>;

internal sealed class PermitTrialHandler(
    Catalog Catalog,
    SqliteWriteContext writer)
    : CommandHandler<PermitTrialCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(PermitTrialCommand message)
    {
        CallableWorkflow target = message.Target;
        if (writer.Queries.Get<ProcedureGrantQuery, string>(
            new ProcedureGrantQuery(
                message.Parent,
                target.Workflow,
                message.Create)).Value != message.Grant
            || !ManagedPublication.Pure(Catalog.DesignFor(target.Version)))
            throw new ApiError(403, "forbidden");
        return writer.Workflow.ProcedureTrials.InsertPermitTrial(
                   message.Parent,
                   target.Binding,
                   message.Grant,
                   message.Create);
    }
}

internal sealed record AvailableProceduresQuery(string Run)
    : IQuery<object>;

internal sealed class AvailableProceduresHandler(
    SqliteWriteContext writer,
    ProcedureAuthority ledger)
    : QueryHandler<AvailableProceduresQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(AvailableProceduresQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
        {
            if (ledger.AuthorityFor(run) is not { } grant)
                return Array.Empty<object>();
            int remaining = Math.Min(16384, Capacity.Current.RequestBytes / 8);
            List<object> choices = [];
            foreach (GrantScope scope in grant.Scopes)
            {
                if (ledger.Offer(scope) is not { } option)
                    continue;
                int bytes = JsonSerializer.SerializeToUtf8Bytes(option).Length;
                if (bytes > remaining)
                    continue;
                remaining -= bytes;
                choices.Add(option);
            }
            return choices;
        }
    }
}
