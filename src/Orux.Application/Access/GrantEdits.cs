using Orux.Core;

namespace Orux.Application.Access;

internal static class GrantEdits
{
    internal static Grant RequireActive(this IGrantReader store, string id)
    {
        Grant? grant =
            store.Load(id);
        return grant is { Active: true } ? grant : throw new ApiError(401, "unauthorized");
    }
}
