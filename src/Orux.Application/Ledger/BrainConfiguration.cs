using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed class BrainConfiguration(
    LedgerSession writer,
    Catalog Catalog,
    LedgerSessions Sessions,
    BrainPolicy Policy,
    BrainProfiles Profiles)
{
    internal BrainRevision PinBrain(string workflow, string version, string profile)
    {
        if (!Catalog.IsPublished(workflow, version)
            || Catalog.DesignFor(version) is not { } design
            || design.Id != workflow)
            throw new ApiError(422, "incompatible_brain");
        if (design.Callable is not { Outcomes: [var outcome] } contract
            || !StringSchema(contract.Input.Contract)
            || !StringSchema(outcome.Schema)
            || !Policy.CoordinatorAllowed(design, []))
            throw new ApiError(422, "incompatible_brain");
        RunSession session = Sessions.NewSession("local", workflow, version, null, null);
        Profiles.PinProfile(session.SessionId, profile);
        writer.Session.MarkBrainSession(session.SessionId);
        return new(workflow, version, session.SessionId);
    }

    private static bool StringSchema(JsonElement? schema) =>
        schema is { ValueKind: JsonValueKind.Object } value
            && value.TryGetProperty("type", out JsonElement type) && type.GetString() == "string";

    internal BrainRevision LastWorking(BrainConfig config)
    {
        if (writer.Brain.ReadLastWorking(config.Active.SessionId) != null)
            return config.Active;
        return config.Previous ?? config.Default;
    }
}
