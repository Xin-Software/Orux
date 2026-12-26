using static Orux.Persistence.Sqlite.GrantAuthority;
using Orux.Application;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainConfiguration;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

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

internal sealed partial class GrantAuthority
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

internal sealed record AuthenticateGrantQuery(string Bearer)
    : IQuery<string?>;

internal sealed class AuthenticateGrantHandler(SqliteWriteContext writer)
    : QueryHandler<AuthenticateGrantQuery, string?>
{
    /// <inheritdoc />
    protected override string? Execute(AuthenticateGrantQuery message)
    {
        string bearer = message.Bearer;
        lock (writer.Sync)
            return writer.Grant.BearerGrants.ReadAuthenticateGrant(
                       SHA256.HashData(Encoding.UTF8.GetBytes(bearer)),
                       DateTimeOffset.UtcNow.ToUnixTimeSeconds()) as string;
    }
}

internal sealed record GrantCurrentQuery(string? Id)
    : IQuery<bool>;

internal sealed class GrantCurrentHandler(SqliteWriteContext writer)
    : QueryHandler<GrantCurrentQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(GrantCurrentQuery message)
    {
        string? id = message.Id;
        lock (writer.Sync)
            return id == null || writer.Grant.BearerGrants.ReadGrantCurrent(
                                id,
                                DateTimeOffset.UtcNow.ToUnixTimeSeconds()) != null;
    }
}

internal sealed record RecordDenialCommand(string Id, string Method)
    : ICommand<Unit>;

internal sealed class RecordDenialHandler(
    SqliteWriteContext writer,
    GrantAuthority ledger)
    : CommandHandler<RecordDenialCommand, Unit>
{
    /// <inheritdoc />
    protected override Unit Execute(RecordDenialCommand message)
    {
        lock (writer.Sync)
            ledger.Audit(message.Id, "denied:" + message.Method, null);

        return default;
    }
}

internal sealed record CheckGrantCommand(
    string Id,
    string Operation,
    string? Resource)
    : ICommand<Unit>;

internal sealed class CheckGrantHandler(
    SqliteWriteContext writer,
    GrantAuthority ledger)
    : CommandHandler<CheckGrantCommand, Unit>
{
    /// <inheritdoc />
    protected override Unit Execute(CheckGrantCommand message)
    {
        lock (writer.Sync)
        {
            ledger.AuthorizeAndAudit(message.Id, message.Operation, message.Resource);
        }

        return default;
    }
}

internal sealed record CreateGrantCommand(string? Caller, Grant Requested)
    : ICommand<object>;

internal sealed class CreateGrantHandler(
    SqliteWriteContext writer,
    GrantAuthority ledger)
    : CommandHandler<CreateGrantCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(CreateGrantCommand message)
    {
        Grant requested = message.Requested;
        if (requested.ExpiresAt <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            throw new ApiError(422, "invalid_expiry");
        Grant grant = message.Caller == null
            ? requested with { Depth = 1 }
            : InheritGrant(requested, ledger.ActiveGrant(message.Caller));
        if (grant.BrainVersion != null)
            ledger.CheckBrainRevision(grant, writer.Brain.RequireBrain());
        string? token = ledger.StoreGrant(grant);
        if (grant.ApproveCustomBrain)
            writer.Grant.CustomBrainGrants.InsertCreateGrant(grant.Id);
        if (grant.Command != null)
            ledger.Tools.BindCommand(grant.Id, grant.Command);
        return new { token, grant };
    }
}

internal sealed record CurrentGrantCommand(string? Caller) : ICommand<object>;

internal sealed class CurrentGrantHandler(GrantAuthority grants)
    : CommandHandler<CurrentGrantCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(CurrentGrantCommand message)
    {
        string? caller = message.Caller;
        Grant? current = caller == null ? null : grants.ActiveGrant(caller);
        grants.Audit(caller, "token/current", caller);
        return current ?? (object)new { id = "operator", canIssue = true };
    }
}

internal sealed record ListGrantsCommand(string? Caller) : ICommand<List<Grant>>;

internal sealed class ListGrantsHandler(SqliteWriteContext writer, GrantAuthority grants)
    : CommandHandler<ListGrantsCommand, List<Grant>>
{
    /// <inheritdoc />
    protected override List<Grant> Execute(ListGrantsCommand message)
    {
        if (message.Caller != null)
            grants.ActiveGrant(message.Caller);
        grants.Audit(message.Caller, "token/list", null);
        return writer.Grant.BearerGrants.ManageGrantId(message.Caller)
            .Select(GrantStore.ReadGrant).ToList();
    }
}

internal sealed record InspectGrantCommand(string? Caller, string? Target) : ICommand<Grant>;

internal sealed class InspectGrantHandler(GrantAuthority grants)
    : CommandHandler<InspectGrantCommand, Grant>
{
    /// <inheritdoc />
    protected override Grant Execute(InspectGrantCommand message)
    {
        Grant visible = grants.VisibleGrant(message.Caller, message.Target);
        grants.Audit(message.Caller, "token/inspect", visible.Id);
        return visible;
    }
}

internal sealed record RevokeGrantCommand(string? Caller, string? Target) : ICommand<Grant>;

internal sealed class RevokeGrantHandler(SqliteWriteContext writer, GrantAuthority grants)
    : CommandHandler<RevokeGrantCommand, Grant>
{
    /// <inheritdoc />
    protected override Grant Execute(RevokeGrantCommand message)
    {
        Grant visible = grants.VisibleGrant(message.Caller, message.Target);
        writer.Grant.BearerGrants.UpdateManageGrant(visible.Id);
        grants.Audit(message.Caller, "token/revoke", visible.Id);
        return visible with { Revoked = true };
    }
}
