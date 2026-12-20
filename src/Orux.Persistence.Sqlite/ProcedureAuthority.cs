using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private sealed record ProcedureBinding(string Version, string GrantId);
    private const string ReviseOperation = "workflow/manage/revise";

    internal object BindProcedures(string version, string? grantId) => writer.Write(
        () =>
        {
            BrainConfig config = RequireBrain();
            if (version != config.Active.Version)
                throw new ApiError(409, "brain_changed");
            if (grantId != null && !ActiveGrant(grantId).Scopes.Any(
                scope => scope.Operation == ReviseOperation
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

    internal string ProcedureGrant(string run, string id)
    {
        lock (writer.Sync)
        {
            Grant? grant = ProcedureAuthority(run);
            if (grant == null || !grant.Scopes.Contains(new(ReviseOperation, id))
                || ProtectedWorkflow(id))
                throw new ApiError(403, "forbidden");
            return grant.Id;
        }
    }

    private bool ProtectedWorkflow(string id) =>
        id == "orux-brain" || Catalog.Builtins.ContainsKey(id) || writer.Scalar(
            """
            SELECT 1 FROM brain_sessions b JOIN sessions s ON s.id=b.session
            WHERE s.workflow=$0 LIMIT 1
            """,
            id
        ) != null;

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
                if (scope.Operation != ReviseOperation)
                    continue;
                string id = scope.Resource;
                if (ProtectedWorkflow(id) || !Catalog.Active.TryGetValue(id, out string? version))
                    continue;
                WorkflowDesign? graph = Catalog.DesignFor(version);
                if (!ManagedPublication.Pure(graph) || Definitions.Draft(id) is not { } draft
                    || draft.Basis != version)
                    continue;
                // A draft can contain unpublished operator edits. Expose published content only.
                JsonElement design = JsonSerializer.SerializeToElement(graph, WorkflowDesign.Json);
                var option = new
                {
                    id,
                    published = version,
                    revision = draft.Revision,
                    dataVersion = 2,
                    design,
                };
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
