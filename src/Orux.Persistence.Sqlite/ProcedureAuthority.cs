using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainConfiguration;
using static Orux.Persistence.Sqlite.BrainInbox;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ProcedureCommands
{
    internal sealed record ProcedureBinding(string Version, string GrantId);
    internal const string CreateOperation = "workflow/manage/create";
    internal const string ReviseOperation = "workflow/manage/revise";

    internal object BindProcedures(string version, string? grantId) => writer.Write(
        () =>
        {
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
        });

    private Grant? ProcedureAuthority(string run)
    {
        BrainConfig config = writer.Brain.RequireBrain();
        if (!config.Enabled || config.Procedures is not { } binding
            || binding.Version != config.Active.Version || !Access.GrantCurrent(binding.GrantId))
            return null;
        if (writer.Brain.BrainInbox.ReadProcedureAuthority(run, config.Active.SessionId)
            is not string source || !IsOperatorEvent(source))
            return null;
        return Access.ActiveGrant(binding.GrantId);
    }

    internal string ProcedureGrant(string run, string id, bool create = false)
    {
        lock (writer.Sync)
        {
            return ApprovedGrant(run, id, create) ?? throw new ApiError(403, "forbidden");
        }
    }

    private string? ApprovedGrant(string run, string id, bool create)
    {
        Grant? grant = ProcedureAuthority(run);
        string operation = create ? CreateOperation : ReviseOperation;
        if (grant == null || !grant.Scopes.Contains(new(operation, id)) || ProtectedWorkflow(id))
            return null;
        return grant.Id;
    }

    internal void PermitTrial(string parent, CallableWorkflow target, string grant, bool create) =>
        writer.Write(
            () =>
            {
                if (ProcedureGrant(parent, target.Workflow, create) != grant
                    || !ManagedPublication.Pure(Catalog.DesignFor(target.Version)))
                    throw new ApiError(403, "forbidden");
                return writer.Workflow.ProcedureTrials.InsertPermitTrial(
                           parent,
                           target.Binding,
                           grant,
                           create);
            });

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

    internal object AvailableProcedures(string run)
    {
        lock (writer.Sync)
        {
            if (ProcedureAuthority(run) is not { } grant)
                return Array.Empty<object>();
            int remaining = Math.Min(16384, Capacity.Current.RequestBytes / 8);
            List<object> choices = [];
            foreach (GrantScope scope in grant.Scopes)
            {
                if (Offer(scope) is not { } option)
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

    private object? Offer(GrantScope scope)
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
