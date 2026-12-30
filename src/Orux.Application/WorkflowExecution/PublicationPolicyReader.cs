using Orux.Core;
using System.Text.Json;

namespace Orux.Application.WorkflowExecution;

internal sealed class PublicationPolicyReader(
    ILedgerSynchronization synchronization,
    IWorkflowReader workflowData,
    Catalog Catalog)
{
    internal PublicationComparison ComparePublication(JsonElement data)
    {
        Fields.Object(data, "id", "version");
        string? id = Fields.Text(data, "id", 64);
        string? version = Fields.Text(data, "version", 100);
        lock (synchronization.Sync)
            return workflowData.ComparePublication(id, version)
                .Select(row => new PublicationComparison(
                    row.Previous is "" ? null : row.Previous,
                    row.Author,
                    row.Rationale,
                    row.Evidence,
                    row.Created,
                    version,
                    row.Previous is "" ? null : Catalog.DesignFor(row.Previous),
                    Catalog.DesignFor(version))).SingleOrDefault()
                        ?? throw new ApiError(404, "unknown_publication");
    }
}
