using Orux.Application;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteToolOperations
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

internal sealed record RecordSelectionFallbackCommand(string Run)
    : ICommand<int>;

internal sealed class RecordSelectionFallbackHandler(
    SqliteWriteContext writer)
    : CommandHandler<RecordSelectionFallbackCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(RecordSelectionFallbackCommand message)
    {
        string run = message.Run;
        writer.Changed(run);
        return 0;
    }
}

internal sealed record RecordResourceCommand(
    string Run,
    Resource Resource)
    : ICommand<int>;

internal sealed class RecordResourceHandler(
    SqliteWriteContext writer,
    SqliteToolOperations ledger)
    : CommandHandler<RecordResourceCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(RecordResourceCommand message)
    {
        string run = message.Run;
        Resource resource = message.Resource;
        ledger.DemandResource(run, resource.Type, resource.Id);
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
        ledger.WriteResolution(run, resource);
        return 0;
    }
}

internal sealed record ResolvedQuery(string Owner, string Run)
    : IQuery<List<object>>;

internal sealed class ResolvedHandler(
    SqliteWriteContext writer,
    SqliteToolOperations ledger)
    : QueryHandler<ResolvedQuery, List<object>>
{
    /// <inheritdoc />
    protected override List<object> Execute(ResolvedQuery message)
    {
        lock (writer.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return writer.Execution.Resolutions.Resolved(message.Run)
                .Select(r => (object)new { type = r.Type, id = r.Id, revision = r.Revision })
                    .ToList();
        }
    }
}
