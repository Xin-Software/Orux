using Orux.Core;
using static Orux.Application.Ledger.DiscoveryCycle;
using static Orux.Application.Ledger.MemoryRecallIndex;

namespace Orux.Application.LearningQueries;

/// <summary>Requests procedure effort data.</summary>
public sealed record ProcedureEffortQuery(BrainReceipt Item)
    : IQuery<object[]>;

internal sealed class ProcedureEffortHandler(
    ProcedureEffortReader reader) : IQueryHandler<ProcedureEffortQuery, object[]>
{
    /// <inheritdoc />
    public Result<object[]> Handle(ProcedureEffortQuery query, CancellationToken cancellation) =>
        Result<object[]>.Success(reader.Read(query));
}

internal sealed class ProcedureEffortReader(
    DocumentTables documentTables,
    LedgerStorage writer,
    EffortHistory ledger)
{
    internal object[] Read(ProcedureEffortQuery message)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
        {
            if (item.RunId is not string run || !ledger.CanCompareEffort(item))
                return [];
            string? profile = IsDiscovery(item.EventId)
                ? ledger.Memory.OriginProfile(run) : ledger.Profiles.CommandProfile(run) ?? "none";
            return documentTables.MemoryPresentations.ProcedureEffort(
                       run,
                       ProcedureMemory,
                       profile)
                           .Select(r => (Id: r.Id, Revision: r.Revision, Event: r.Event))
                               .ToList().Select(
                                   x => (object)new
                                   {
                                       id = x.Id,
                                       revision = x.Revision,
                                       effort = ledger.ExperienceEffort(x.Event),
                                   }).ToArray();
        }
    }
}
