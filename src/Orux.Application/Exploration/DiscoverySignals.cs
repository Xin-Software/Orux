using static Orux.Application.Exploration.DiscoveryEvents;
using Orux.Core;
using System.Text.Json.Nodes;
using static Orux.Application.Brain.BrainInbox;

namespace Orux.Application.Exploration;

/// <summary>Records interest and evidence for discovery.</summary>
public sealed class DiscoverySignals
{
    private readonly ICommandBus commands;
    private readonly DiscoveryEvidence discoveryEvidence;
    private readonly Catalog Catalog;

    internal DiscoverySignals(
        ICommandBus commands,
        DiscoveryEvidence discoveryEvidence,
        Catalog Catalog)
    {
        this.commands = commands;
        this.discoveryEvidence = discoveryEvidence;
        this.Catalog = Catalog;
    }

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

    internal sealed record OpportunityCue(
        string Origin,
        string Reason,
        string? Review,
        string? Subject);

    private static void AssessInterest(JsonObject request)
    {
        string decision = (string?)request["decision"] ?? "discover";
        if (decision is not ("discover" or "defer" or "dismiss" or "resolve")
            || (long?)request["estimateTokens"] is < 0
            || (long?)request["investmentTokens"] is < 0)
            throw new ApiError(422, "invalid_assessment");
        if (decision != "discover")
            request["priority"] = "dormant";
    }
}
