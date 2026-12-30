using static Orux.Application.Recall.RelationshipHistory;
using static Orux.Application.Exploration.LinkRevision;
using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Application.DiscoveryCommands;

/// <summary>Requests the relate operation.</summary>
public sealed record RelateCommand(
    BrainReceipt Item,
    JsonObject Request,
    bool Assessed)
    : ICommand<object>;

internal sealed class RelateHandler(
    RelationshipHistory Memory,
    DiscoveryCycleReader discoveryReader,
    LinkRevision ledger)
    : ISyncCommandHandler<RelateCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(RelateCommand message, CancellationToken cancellation)
    {
        JsonObject request = message.Request;
        List<LinkTurn> turns = discoveryReader.LinkTurns(message.Item);
        LinkTurn? newer = turns.Find(t => t.Event == (string?)request["newer"]);
        LinkTurn? older = turns.Find(t => t.Event == (string?)request["older"]);
        if (newer == null || older == null || newer.Seq <= older.Seq)
            throw new ApiError(422, "invalid_relationship");
        string kind = (string?)request["kind"] ?? "";
        string previous = (string?)request["previous"] ?? "";
        if (kind != "none" && !ExchangeLink.ValidKind(kind))
            throw new ApiError(422, "invalid_relationship");
        LinkAssessment? review = message.Assessed ? Memory.Assessment(request, turns) : null;
        return Result<object>.Success(
            ledger.ChangeLink(message.Item, newer, older, previous, kind, review));
    }
}
