using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using Orux.Core;
using static Orux.Application.Ledger.BrainConfiguration;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

/// <summary>Carries command binding data.</summary>
public sealed record CommandBinding(string WorkflowVersion, string EnvironmentId);

/// <summary>Carries grant scope data.</summary>
public sealed record GrantScope(string Operation, string Resource);

/// <summary>Carries grant data.</summary>
public sealed record Grant(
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
    /// <summary>Requests the  operation.</summary>
    public CommandBinding? Command { get; init; }
    /// <summary>Indicates whether approve custom brain applies.</summary>
    public bool ApproveCustomBrain { get; init; }
    /// <summary>Indicates whether active applies.</summary>
    public bool Active => !Revoked && ExpiresAt > DateTimeOffset.UtcNow.ToUnixTimeSeconds();
}

public sealed partial class GrantAuthority
{
    internal Grant VisibleGrant(string? caller, string? target)
    {
        if (caller != null)
            ActiveGrant(caller);
        return writer.Grant.BearerGrants.ManageGrant(caller, target)
            .Select(GrantStore.ReadGrant).SingleOrDefault()
                ?? throw new ApiError(404, "unknown_grant");
    }

    internal Grant ActiveGrant(string id) => writer.Grant.ActiveGrant(id);

    internal void Audit(string? caller, string operation, string? target) =>
        writer.Grant.GrantAudit.InsertAudit(Now(), caller, operation, target);

    internal void RequireScope(string id, string operation, string? resource)
    {
        Grant grant = ActiveGrant(id);
        if (operation != "initialize" && !grant.Scopes.Contains(new(operation, resource!)))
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

    internal bool RunGrantCurrent(string run) => writer.Queries.Get<GrantCurrentQuery, bool>(
        new GrantCurrentQuery(writer.Grant.GrantRuns.ReadRunGrantCurrent(run) as string)).Value;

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

    internal static Grant InheritGrant(Grant requested, Grant parent)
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
}
