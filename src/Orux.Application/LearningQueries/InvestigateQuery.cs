using static Orux.Application.Exploration.DiscoveryEvents;
using static Orux.Application.Learning.ReflectionEvidence;
using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Application.LearningQueries;

/// <summary>Requests investigate data.</summary>
public sealed record InvestigateQuery(
    BrainReceipt Item,
    JsonObject Request)
    : IQuery<object>;

internal sealed class InvestigateHandler(
    ActivationReader activationReader,
    IDiscoveryReader discovery,
    ReflectionEvidence ledger)
    : ISyncQueryHandler<InvestigateQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(InvestigateQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        JsonObject request = message.Request;
        if (activationReader.Read(new ActivationQuery(item.RunId!)).External)
            throw new ApiError(403, "forbidden");
        string id = (string?)request["eventId"] ?? item.EventId;
        if (IsDiscovery(item.EventId))
        {
            string? origin = discovery.ReadDiscoveryOrigin(DiscoveryItem(item.EventId));
            if (id == item.EventId)
                id = origin ?? throw new ApiError(403, "outside_discovery_scope");
            if (id != origin && !discovery.IsMember(item.Text, id))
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
