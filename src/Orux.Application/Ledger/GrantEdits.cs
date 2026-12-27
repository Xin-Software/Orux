using Orux.Core;

namespace Orux.Application.Ledger;

internal static class GrantEdits
{
    internal static Grant RequireActive(this IGrantStore store, string id)
    {
        Grant? grant =
            store.ActiveGrant(id).SingleOrDefault();
        return grant is { Active: true } ? grant : throw new ApiError(401, "unauthorized");
    }
}
