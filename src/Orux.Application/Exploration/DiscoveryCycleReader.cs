using static Orux.Application.Exploration.LinkRevision;
using static Orux.Application.Recall.ExchangeTraversal;
using static Orux.Application.Exploration.DiscoveryEvents;
using static Orux.Application.Conversations.DialogueRecall;
using Orux.Core;

namespace Orux.Application.Exploration;

internal sealed class DiscoveryCycleReader(
    IBrainReader brainData,
    IConversationReader conversationData,
    IDiscoveryReader discoveryData,
    IRelationshipReader relationshipData,
    ConversationAttentionReader attentionReader,
    EffortHistoryReader effortReader)
{
    // A background run can inspect only this slice of the originating operator route.
    internal List<LinkTurn> LinkTurns(BrainReceipt item)
    {
        if (!IsDiscovery(item.EventId))
            throw new ApiError(403, "discovery_required");
        int limit = Math.Min(8, brainData.RequireBrain().Settings.HistoryLimit);
        var scope = discoveryData.LinkTurns(item.RunId).Select(r => new
        {
            Thread = r.Thread,
            Route = r.Route,
            Seq = r.Seq,
            Message = r.Message,
        }).SingleOrDefault();
        if (scope == null || limit < 2)
            return [];
        DialogueMatch? related = attentionReader.ActivateDialogue(
            scope.Thread,
            scope.Route,
            scope.Message,
            scope.Seq,
            limit - 1);
        List<LinkTurn> turns = conversationData.LinkTurns(
                                scope.Thread,
                                scope.Route,
                                scope.Seq,
                                limit,
                                related?.Seq)
                                    .Select(r => new LinkTurn(r.Seq, r.Event, r.Message, r.Reply))
                                        .ToList();
        return turns.FirstOrDefault()?.Seq == scope.Seq ? turns : [];
    }

    internal List<Relationship> PairLinks(LinkTurn newer, LinkTurn older) =>
        relationshipData.PairLinks(newer.Seq, older.Seq)
            .Select(r => new Relationship(newer.Event, r.Kind, older.Event, r.Origin)).ToList();

    internal List<Assessment> Assessments(string query) =>
        discoveryData.Assessments(query).Select(r => new Assessment(
            r.Topic,
            r.Motivation,
            r.Priority ?? "normal",
            r.Origins,
            r.Origin,
            r.Decision,
            effortReader.ExperienceEffort(r.Origin))).ToList();

    internal List<InvestigationCostsProjection> InvestigationCosts() =>
        discoveryData.InvestigationCosts();
}
