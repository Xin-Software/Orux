using Orux.Core;
using System.Text.Json;
using static Orux.Application.Brain.BrainInbox;
using static Orux.Application.WorkflowExecution.ProcedureAuthority;

namespace Orux.Application.WorkflowExecution;

internal sealed class ProcedureAuthorityReader(
    IBrainReader brainData,
    IGrantReader grantData,
    ISessionStateReader sessionData,
    IWorkflowReader workflowData,
    Catalog Catalog,
    GrantAccessReader grantAccessReader)
{
    internal Grant? AuthorityFor(string run)
    {
        BrainConfig config = brainData.RequireBrain();
        if (!config.Enabled || config.Procedures is not { } binding
            || binding.Version
                != config.Active.Version || !grantData.Current(binding.GrantId))
            return null;
        if (brainData.ReadProcedureAuthority(run, config.Active.SessionId)
            is not string source || !IsOperatorEvent(source))
            return null;
        return grantAccessReader.ActiveGrant(binding.GrantId);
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
        return workflowData.CallableAvailable(parent, target.Binding)
            .Select(r => (Grant: r.GrantId, Create: r.Creation)).ToList().Any(
                trial => ApprovedGrant(parent, target.Workflow, trial.Create) == trial.Grant);
    }

    internal bool ProtectedWorkflow(string id) =>
        id == "orux-brain" || Catalog.Builtins.ContainsKey(id)
            || sessionData.IsWorkflowProtected(id);

    internal bool Vacant(string id)
    {
        if (!WorkflowDesign.Identifier(id) || ProtectedWorkflow(id))
            return false;
        return !Catalog.Active.ContainsKey(id) && workflowData.Draft(id) == null
            && workflowData.HistoryVersions(id).Count == 0;
    }

    internal ProcedureOffer? Offer(GrantScope scope)
    {
        string id = scope.Resource;
        if (scope.Operation == CreateOperation && Vacant(id))
            return new(id, Create: true);
        if (scope.Operation != ReviseOperation || ProtectedWorkflow(id)
            || !Catalog.Active.TryGetValue(id, out string? version))
            return null;
        WorkflowDesign? graph = Catalog.DesignFor(version);
        if (!ManagedPublication.Pure(graph) || workflowData.Draft(id) is not { } draft
            || draft.Basis != version)
            return null;
        // A draft can contain unpublished operator edits. Expose published content only.
        return new(
            id,
            Published: version,
            Revision: draft.Revision,
            Design: JsonSerializer.SerializeToElement(graph, WorkflowDesign.Json));
    }

    internal bool ProcedureCommitted(string run) =>
        workflowData.IsProcedureCommitted(run);
}
