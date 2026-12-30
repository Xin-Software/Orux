using Orux.Core;

namespace Orux.Application.Documents;

internal static class MemoryEdits
{
    internal static MemoryRevision Save(
        this IMemoryStore store,
        string owner,
        string run,
        string text,
        long expectedRevision)
    {
        MemoryNote current = store.Load(owner, run) ?? throw new ApiError(404, "unknown_run");
        if (!MemoryNote.Valid(text))
            throw new ApiError(422, "invalid_memory");
        if (current.Edit(expectedRevision, text) is not { } next || !store.Save(next))
            throw new ApiError(409, "memory_conflict");
        return new MemoryRevision(run, next.Revision);
    }
}
