using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ToolCommands
{
    /// <summary>Marks the run record changed after a resource selection falls back.</summary>
    public void RecordSelectionFallback(string run) => writer.Write(
        () =>
        {
            writer.Changed(run);
            return 0;
        });

    /// <summary>Records a resolved resource and pins applicable provider revisions.</summary>
    public void RecordResource(string run, Resource resource) => writer.Write(
        () =>
        {
            DemandResource(run, resource.Type, resource.Id);
            if (resource.Type == "provider" && resource.Capabilities != null &&
                writer.Execution.Runs.GetSessionById(run) is string session)
            {
                writer.Session.SessionProviders.InsertRecordResource(
                    session,
                    resource.Id,
                    resource.Revision);
                if (!Equals(
                    writer.Session.SessionProviders.ReadRecordResource(session, resource.Id),
                    resource.Revision))
                    throw new InvalidDataException("provider_binding_changed");
            }
            WriteResolution(run, resource);
            return 0;
        });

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
    public List<object> Resolved(string owner, string run)
    {
        lock (writer.Sync)
        {
            Runs.Get(owner, run);
            return writer.Execution.Resolutions.Resolved(run)
                .Select(r => (object)new { type = r.Type, id = r.Id, revision = r.Revision })
                    .ToList();
        }
    }
}
