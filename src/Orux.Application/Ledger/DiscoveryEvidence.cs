using System.Text.Json.Nodes;
using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.Ledger;

public sealed partial class DiscoveryCycle
{
    /// <summary>Records a request for attention.</summary>
    public object RequestInterest(BrainReceipt item, JsonObject request)
    {
        if (!IsOperatorEvent(item.EventId) && !IsDiscovery(item.EventId))
            throw new ApiError(403, "forbidden");
        AssessInterest(request);
        string text = discoveryEvidence.ValidateInterest(request);
        return commands.Send<RequestInterestCommand, object>(
            new RequestInterestCommand(item, text)).Require();
    }

    internal static bool HasSupport(StoredDocument doc) =>
        doc.EvidenceEvents is { Length: > 0 } || doc.References is { Length: > 0 };

    /// <summary>Records a signal.</summary>
    public object Signal(BrainReceipt item, JsonObject request)
    {
        if (!IsDiscovery(item.EventId))
            throw new ApiError(403, "discovery_required");
        string id = Fields.Key((string?)request["id"]);
        string relevance = (string?)request["relevance"] ?? "";
        if (string.IsNullOrWhiteSpace(relevance) || relevance.Length > 256)
            throw new ApiError(422, "invalid_signal");
        Catalog.Secrets.Reject(relevance);
        return commands.Send<SignalCommand, object>(
            new SignalCommand(item, request, id, relevance)).Require();
    }

    object IDiscoveryCycleProjection.Assessments(string query) =>
        discoveryEvidence.Assessments(query);
}
