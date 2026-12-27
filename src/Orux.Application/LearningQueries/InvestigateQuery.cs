using static Orux.Application.Ledger.ReflectionEvidence;
using System.Text.Json.Nodes;
using Orux.Core;
using static Orux.Application.Ledger.DiscoveryCycle;

namespace Orux.Application.LearningQueries;

/// <summary>Requests investigate data.</summary>
public sealed record InvestigateQuery(
    BrainReceipt Item,
    JsonObject Request)
    : IQuery<object>;

internal sealed class InvestigateHandler(
    ActivationReader activationReader,
    ILedgerReader ledgerReader,
    DiscoveryCycle Discovery,
    ReflectionEvidence ledger)
    : ISyncQueryHandler<InvestigateQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(InvestigateQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        JsonObject request = message.Request;
        lock (ledgerReader.Sync)
        {
            if (activationReader.Read(new ActivationQuery(item.RunId!)).External)
                throw new ApiError(403, "forbidden");
            string id = (string?)request["eventId"] ?? item.EventId;
            if (IsDiscovery(item.EventId))
            {
                string? origin = Discovery.DiscoveryOrigin(item.EventId);
                if (id == item.EventId)
                    id = origin ?? throw new ApiError(403, "outside_discovery_scope");
                if (id != origin && !Discovery.DiscoveryMember(item.Text, id))
                    throw new ApiError(403, "outside_discovery_scope");
            }
            string run = id == item.EventId ? item.RunId! : ledger.EvidenceRun(item, id);
            object result = request["callId"] is { } key
                ? ledger.ObservationPage(run, key.GetValue<string>(), request)
                : ledger.RunEvidence(
                    id,
                    run,
                    EvidenceBudget,
                    (string?)request["cursor"],
                    (string?)request["childCursor"]);
            if (Capacity.SerializedSize(result) > EvidenceBudget)
                throw new ApiError(413, "evidence_page_too_large");
            return Result<object>.Success(result);
        }
    }
}
