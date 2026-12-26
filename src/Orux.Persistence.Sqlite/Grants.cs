using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainConfiguration;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed record CommandBinding(string WorkflowVersion, string EnvironmentId);

internal sealed record GrantScope(string Operation, string Resource);

internal sealed record Grant(
    string Id,
    string? ParentId,
    long ExpiresAt,
    bool CanIssue,
    GrantScope[] Scopes,
    string? BrainVersion,
    int RemainingInputs,
    bool Revoked,
    int Depth)
{
    public CommandBinding? Command { get; init; }
    public bool ApproveCustomBrain { get; init; }
    public bool Active => !Revoked && ExpiresAt > DateTimeOffset.UtcNow.ToUnixTimeSeconds();
}

internal sealed partial class GrantCommands
{
    internal Grant ActiveGrant(string id) => writer.Grant.ActiveGrant(id);

    internal string? AuthenticateGrant(string bearer)
    {
        lock (writer.Sync)
            return writer.Grant.BearerGrants.ReadAuthenticateGrant(
                       SHA256.HashData(Encoding.UTF8.GetBytes(bearer)),
                       DateTimeOffset.UtcNow.ToUnixTimeSeconds()) as string;
    }

    internal bool GrantCurrent(string? id)
    {
        lock (writer.Sync)
            return id == null || writer.Grant.BearerGrants.ReadGrantCurrent(
                                id,
                                DateTimeOffset.UtcNow.ToUnixTimeSeconds()) != null;
    }

    internal void Audit(string? caller, string operation, string? target) =>
        writer.Grant.GrantAudit.InsertAudit(Now(), caller, operation, target);

    internal void RecordDenial(string id, string method)
    {
        lock (writer.Sync)
            Audit(id, "denied:" + method, null);
    }

    internal void RequireScope(string id, string operation, string? resource)
    {
        Grant grant = ActiveGrant(id);
        if (operation != "initialize" && !grant.Scopes.Contains(new(operation, resource!)))
            throw new ApiError(403, "forbidden");
    }

    internal void CheckGrant(string id, string operation, string? resource)
    {
        lock (writer.Sync)
        {
            RequireScope(id, operation, resource);
            Audit(id, operation, resource);
        }
    }

    // Charge the full chain exactly once at admission. A zero balance after reserving
    // the final input still entitles that event to dispatch.
    internal void CheckBrainGrant(string id, string thread, BrainConfig config, bool reserve)
    {
        Grant grant = ActiveGrant(id);
        GrantScope scope = new("brain/send", thread[(id.Length + 2)..]);
        for (Grant? current = grant;
            current != null;
            current = ParentGrant(current))
        {
            if (!current.Scopes.Contains(scope) || current.RemainingInputs < 0)
                throw new ApiError(403, "forbidden");
            CheckBrainRevision(current, config);
        }
        if (reserve)
            ChargeGrant(grant);
    }

    private Grant? ParentGrant(Grant grant) =>
        grant.ParentId is { } parent ? ActiveGrant(parent) : null;

    private void CheckBrainRevision(Grant grant, BrainConfig config)
    {
        if (grant.BrainVersion != config.Active.Version)
            throw new ApiError(403, "forbidden");
        if (grant.BrainVersion == config.Default.Version)
            return;
        if (!grant.ApproveCustomBrain)
            throw new ApiError(403, "forbidden");
        if (Catalog.DesignFor(grant.BrainVersion) is not { } design ||
            !Policy.CoordinatorAllowed(design, [], integration: true))
            throw new ApiError(422, "incompatible_integration");
    }

    internal bool RunGrantCurrent(string run) => GrantCurrent(
        writer.Grant.GrantRuns.ReadRunGrantCurrent(run) as string);

    internal void BindGrant(Submission input, string run)
    {
        Grant grant = ActiveGrant(input.GrantId!);
        if (input.BrainEvent == null)
        {
            if (input.SessionId != null || !grant.Scopes.Contains(new("run/submit", input.Version)))
                throw new ApiError(403, "forbidden");
            if (Catalog.DesignFor(input.Version) is not { Callable.Grants.Length: 0 } graph
                || graph.Id != input.Workflow
                || graph.Rows.Any(row => row.Kind is not ("Workflow Input" or "Return")))
                throw new ApiError(403, "forbidden");
            ChargeGrant(grant);
        }
        writer.Grant.GrantRuns.InsertBindGrant(run, grant.Id);
    }

    private void ChargeGrant(Grant grant)
    {
        int charged = writer.Grant.BearerGrants.UpdateChargeGrant(grant.Id);
        if (charged != grant.Depth)
            throw new ApiError(429, "grant_exhausted");
    }

    internal object CreateGrant(string? caller, Grant requested) => writer.Write(
        () =>
        {
            if (requested.ExpiresAt <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                throw new ApiError(422, "invalid_expiry");
            Grant grant = caller == null
                ? requested with { Depth = 1 }
                : InheritGrant(requested, ActiveGrant(caller));
            if (grant.BrainVersion != null)
                CheckBrainRevision(grant, writer.Brain.RequireBrain());
            string? token = StoreGrant(grant);
            if (grant.ApproveCustomBrain)
                writer.Grant.CustomBrainGrants.InsertCreateGrant(grant.Id);
            if (grant.Command != null)
                Tools.BindCommand(grant.Id, grant.Command);
            return new { token, grant };
        });

    private static Grant InheritGrant(Grant requested, Grant parent)
    {
        if (!parent.CanIssue || parent.Depth >= 8 || requested.ExpiresAt > parent.ExpiresAt
            || requested.Scopes.Except(parent.Scopes).Any())
            throw new ApiError(403, "forbidden");
        if (requested.RemainingInputs > parent.RemainingInputs
            || (requested.BrainVersion != null && requested.BrainVersion != parent.BrainVersion))
            throw new ApiError(403, "forbidden");
        return requested with
        {
            Depth = parent.Depth + 1,
            ParentId = parent.Id,
            ApproveCustomBrain = requested.BrainVersion != null && parent.ApproveCustomBrain,
        };
    }

    internal string? StoreGrant(Grant grant)
    {
        string? token = grant.Command == null
            ? Convert.ToHexString(RandomNumberGenerator.GetBytes(32)) : null;
        writer.Grant.BearerGrants.InsertStoreGrant(
            grant.Id,
            grant.ParentId,
            token == null ? null : SHA256.HashData(Encoding.UTF8.GetBytes(token)),
            grant.ExpiresAt,
            grant.CanIssue,
            JsonSerializer.Serialize(grant.Scopes),
            grant.BrainVersion,
            grant.RemainingInputs,
            grant.Depth);
        Audit(grant.ParentId, "token/create", grant.Id);
        return token;
    }

    internal object ManageGrant(string? caller, string operation, string? target) =>
        writer.Write<object>(
            () =>
            {
                Grant? current = caller == null ? null : ActiveGrant(caller);
                if (operation == "token/current")
                {
                    Audit(caller, operation, caller);
                    return current ?? (object)new { id = "operator", canIssue = true };
                }
                if (operation == "token/list")
                {
                    Audit(caller, operation, null);
                    return writer.Grant.BearerGrants.ManageGrantId(caller)
                        .Select(GrantStore.ReadGrant).ToList();
                }
                Grant visible =
                    writer.Grant.BearerGrants.ManageGrant(caller, target)
                        .Select(GrantStore.ReadGrant).SingleOrDefault()
                            ?? throw new ApiError(404, "unknown_grant");
                if (operation == "token/revoke")
                {
                    writer.Grant.BearerGrants.UpdateManageGrant(target);
                    visible = visible with { Revoked = true };
                }
                Audit(caller, operation, visible.Id);
                return visible;
            });
}
