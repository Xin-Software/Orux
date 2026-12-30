using Orux.Core;
using System.Text.Json;

namespace Orux.Application.ToolExecution;

internal sealed class ToolOperationsReader(
    IDispatchReader dispatchData,
    Catalog Catalog)
{
    internal string[]? Scope(string run, string block) =>
        dispatchData.ReadScope(run, block)
            is string json ? JsonSerializer.Deserialize<string[]>(json) : null;

    internal bool HasProviderSnapshot(string run) =>
        dispatchData.HasRun(run);

    internal bool ProviderSnapshotCurrent(string run) =>
        dispatchData.ProviderSnapshotCurrent(run)
            .Select(reader => (Provider: reader.Provider, Revision: reader.Revision)).ToList().All(
                snapshot => Catalog.Access.Find("provider", snapshot.Provider)?.Revision
                == snapshot.Revision);

    internal ArtifactSlice ArtifactPage(string run, string id, long offset, int limit)
    {
        if (offset is < 0 or > 131072)
            throw new ApiError(422, "invalid_artifact_offset");
        return dispatchData.ArtifactPage(
                   run,
                   id,
                   DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                   offset,
                   limit) ?? throw new ApiError(404, "unknown_artifact");
    }

    internal bool ScopeDenies(string run, string block, string key) =>
        Scope(run, block) is { } scope && !scope.Contains(key);

    internal bool SnapshotPermits(string run, string provider)
    {
        string? revision =
            dispatchData.ReadSnapshotPermits(run, provider);
        return revision != null && Catalog.Access.Find("provider", provider)?.Revision == revision;
    }
}
