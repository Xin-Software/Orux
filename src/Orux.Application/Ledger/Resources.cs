using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerToolOperations
{
    /// <summary>Marks the run record changed after a resource selection falls back.</summary>
    public void RecordSelectionFallback(string run) =>
        _ = writer.Commands.Send<RecordSelectionFallbackCommand, int>(
            new RecordSelectionFallbackCommand(run)).Value;

    /// <summary>Records a resolved resource and pins applicable provider revisions.</summary>
    public void RecordResource(string run, Resource resource) =>
        _ = writer.Commands.Send<RecordResourceCommand, int>(
            new RecordResourceCommand(run, resource)).Value;

    internal void WriteResolution(string run, Resource resource)
    {
        writer.Execution.Resolutions.InsertWriteResolution(
            run,
            resource.Type,
            resource.Id,
            resource.Revision);
        writer.Changed(run);
    }

    /// <summary>Lists resource resolutions for a run belonging to the supplied owner.</summary>
    public List<object> Resolved(string owner, string run) =>
        writer.Queries.Get<ResolvedQuery, List<object>>(
            new ResolvedQuery(owner, run)).Value;
}
