using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed class GrantStore(LedgerSession db)
{
    internal BearerGrantsMap BearerGrants => db.Storage.Grant.BearerGrants;
    internal CustomBrainGrantsMap CustomBrainGrants => db.Storage.Grant.CustomBrainGrants;
    internal CommandGrantsMap CommandGrants => db.Storage.Grant.CommandGrants;
    internal GrantRunsMap GrantRuns => db.Storage.Grant.GrantRuns;
    internal GrantAuditMap GrantAudit => db.Storage.Grant.GrantAudit;

    internal static Grant ReadGrant(BearerGrantsMap.GrantRow r) =>
        new(
            r.Id,
            r.Parent,
            r.Expires,
            r.Issue,
            JsonSerializer.Deserialize<GrantScope[]>(r.Scopes)!,
            r.Version,
            r.Remaining,
            r.Revoked,
            r.Depth)
        {
            ApproveCustomBrain = r.ApproveCustomBrain,
            Command = r.Workflow is null ? null : new(r.Workflow!, r.Environment),
        };

    internal Grant ActiveGrant(string id)
    {
        Grant? grant =
            BearerGrants.ActiveGrant(id).Select(ReadGrant).SingleOrDefault();
        return grant is { Active: true } ? grant : throw new ApiError(401, "unauthorized");
    }
}
