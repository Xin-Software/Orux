using System.Security.Cryptography;
using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

public sealed partial class GrantAuthority
{
    internal Grant VisibleGrant(string? caller, string? target)
    {
        if (caller != null)
            ActiveGrant(caller);
        return writer.Grant.FindVisible(caller, target)
                ?? throw new ApiError(404, "unknown_grant");
    }

    internal Grant ActiveGrant(string id) => writer.Grant.RequireActive(id);

    internal void Audit(string? caller, string operation, string? target) =>
        writer.Grant.Audit(Now(), caller, operation, target);

    internal void RequireScope(string id, string operation, string? resource) =>
        RequireScope(writer.Grant, id, operation, resource);

    internal static void RequireScope(
        IGrantReader reader, string id, string operation, string? resource)
    {
        Grant grant = reader.RequireActive(id);
        if (operation != "initialize" && !Authority(grant).Allows(operation, resource!))
            throw new ApiError(403, "forbidden");
    }

    internal void AuthorizeAndAudit(string id, string operation, string? resource)
    {
        RequireScope(id, operation, resource);
        Audit(id, operation, resource);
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

    internal void CheckBrainRevision(Grant grant, BrainConfig config)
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

    internal bool RunGrantCurrent(string run) =>
        writer.Grant.Current(writer.Grant.GrantForRun(run));

    internal void BindGrant(Submission input, string run)
    {
        Grant grant = ActiveGrant(input.GrantId!);
        if (input.BrainEvent == null)
        {
            if (input.SessionId != null || !Authority(grant).Allows("run/submit", input.Version))
                throw new ApiError(403, "forbidden");
            if (Catalog.DesignFor(input.Version) is not { Callable.Grants.Length: 0 } graph
                || graph.Id != input.Workflow
                || graph.Rows.Any(row => row.Kind is not ("Workflow Input" or "Return")))
                throw new ApiError(403, "forbidden");
            ChargeGrant(grant);
        }
        writer.Grant.BindRun(run, grant.Id);
    }

    private void ChargeGrant(Grant grant)
    {
        AccessGrant authority = Authority(grant);
        if (!authority.CanCharge || !writer.Grant.TryChargeLineage(authority))
            throw new ApiError(429, "grant_exhausted");
    }

    internal static Grant InheritGrant(Grant requested, Grant parent)
    {
        if (!Authority(parent).CanDelegate(Authority(requested)))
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
        writer.Grant.Add(grant, token);
        Audit(grant.ParentId, "token/create", grant.Id);
        return token;
    }

    internal static AccessGrant Authority(Grant grant) => new(
        grant.Id,
        grant.ExpiresAt,
        grant.CanIssue,
        grant.Depth,
        grant.RemainingInputs,
        grant.BrainVersion,
        grant.Scopes.Select(s => (s.Operation, s.Resource)));
}
