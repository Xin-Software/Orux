using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.Ledger;

internal sealed partial class ProcedureAuthority : IProcedureAuthorityProjection
{
    internal const string CreateOperation = "workflow/manage/create";
    internal const string ReviseOperation = "workflow/manage/revise";

    /// <inheritdoc />
    public Grant? AuthorityFor(string run)
    {
        BrainConfig config = writer.Brain.RequireBrain();
        if (!config.Enabled || config.Procedures is not { } binding
            || binding.Version
                != config.Active.Version || !writer.Grant.Current(binding.GrantId))
            return null;
        if (writer.Brain.ReadProcedureAuthority(run, config.Active.SessionId)
            is not string source || !IsOperatorEvent(source))
            return null;
        return Access.ActiveGrant(binding.GrantId);
    }

    /// <inheritdoc />
    public string? ApprovedGrant(string run, string id, bool create)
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
        return writer.Workflow.CallableAvailable(parent, target.Binding)
            .Select(r => (Grant: r.GrantId, Create: r.Creation)).ToList().Any(
                trial => ApprovedGrant(parent, target.Workflow, trial.Create) == trial.Grant);
    }

    internal bool ProtectedWorkflow(string id) =>
        id == "orux-brain" || Catalog.Builtins.ContainsKey(id)
            || writer.Session.IsWorkflowProtected(id);

    internal bool Vacant(string id)
    {
        if (!WorkflowDesign.Identifier(id) || ProtectedWorkflow(id))
            return false;
        return !Catalog.Active.ContainsKey(id) && writer.Workflow.Draft(id) == null
            && writer.Workflow.HistoryVersions(id).Count == 0;
    }

    /// <inheritdoc />
    public object? Offer(GrantScope scope)
    {
        string id = scope.Resource;
        if (scope.Operation == CreateOperation && Vacant(id))
            return new { id, create = true, dataVersion = 2 };
        if (scope.Operation != ReviseOperation || ProtectedWorkflow(id)
            || !Catalog.Active.TryGetValue(id, out string? version))
            return null;
        WorkflowDesign? graph = Catalog.DesignFor(version);
        if (!ManagedPublication.Pure(graph) || writer.Workflow.Draft(id) is not { } draft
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
