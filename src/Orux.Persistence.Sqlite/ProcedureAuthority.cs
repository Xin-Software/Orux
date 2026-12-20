using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private sealed record ProcedureBinding(string Version, string GrantId);
    private const string CreateOperation = "workflow/manage/create";
    private const string ReviseOperation = "workflow/manage/revise";

    internal object BindProcedures(string version, string? grantId) => writer.Write(
        () =>
        {
            BrainConfig config = RequireBrain();
            if (version != config.Active.Version)
                throw new ApiError(409, "brain_changed");
            if (grantId != null && !ActiveGrant(grantId).Scopes.Any(
                scope => scope.Operation is ReviseOperation or CreateOperation
            ))
                throw new ApiError(403, "forbidden");
            StoreBrain(
                config with
                {
                    Procedures = grantId == null ? null : new ProcedureBinding(version, grantId),
                }
            );
            Audit(null, "brain/authority", grantId);
            return new { version, grantId };
        }
    );

    private Grant? ProcedureAuthority(string run)
    {
        BrainConfig config = RequireBrain();
        if (!config.Enabled || config.Procedures is not { } binding
            || binding.Version != config.Active.Version || !GrantCurrent(binding.GrantId))
            return null;
        if (writer.Scalar(
            """
            SELECT b.event FROM brain_inbox b JOIN runs r ON r.id=b.run
            WHERE b.run=$0 AND r.session=$1 AND b.state='running'
            """,
            run,
            config.Active.SessionId
        ) is not string source || !IsOperatorEvent(source))
            return null;
        return ActiveGrant(binding.GrantId);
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
                return writer.Exec(
                    "INSERT OR IGNORE INTO procedure_trials VALUES($0,$1,$2,$3)",
                    parent,
                    target.Binding,
                    grant,
                    create
                );
            }
        );

    private bool CallableAvailable(string parent, CallableWorkflow target)
    {
        if (Catalog.Available(target))
            return true;
        // The unpublished binding is visible only to this activation while its grant is current.
        return writer.Rows(
            "SELECT grant_id,creation FROM procedure_trials WHERE parent=$0 AND binding=$1",
            r => (Grant: r.GetString(0), Create: r.GetBoolean(1)),
            parent,
            target.Binding
        ).Any(
            trial => ApprovedGrant(parent, target.Workflow, trial.Create) == trial.Grant
        );
    }

    private bool ProtectedWorkflow(string id) =>
        id == "orux-brain" || Catalog.Builtins.ContainsKey(id) || writer.Scalar(
            """
            SELECT 1 FROM brain_sessions b JOIN sessions s ON s.id=b.session
            WHERE s.workflow=$0 LIMIT 1
            """,
            id
        ) != null;

    private bool Vacant(string id)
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
