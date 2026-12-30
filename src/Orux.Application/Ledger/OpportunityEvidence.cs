using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class DiscoveryCycle
{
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

    object IDiscoveryCycleProjection.InvestigationCosts() =>
        discoveryEvidence.InvestigationCosts();
}
