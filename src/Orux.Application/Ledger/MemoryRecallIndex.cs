using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class MemoryRecallIndex : IMemoryRecallIndexProjection
{
    private readonly ICommandBus commands;
    private readonly IConversationReader conversationData;
    private readonly IDiscoveryReader discoveryData;
    private readonly IDocumentStore documentData;
    private readonly IQueryBus queries;
    private readonly IRelationshipStore relationshipData;
    private readonly ILedgerSynchronization synchronization;
    private readonly BrainProfiles Profiles;
    private readonly MemoryRecall RecallQueries;
    private readonly Catalog Catalog;
    private readonly DocumentLibrary Documents;
    private readonly BeliefRevision Beliefs;
    private readonly DiscoveryQueue discoveryQueue;

    internal MemoryRecallIndex(
        ICommandBus commands,
        IConversationReader conversationData,
        IDiscoveryReader discoveryData,
        IDocumentStore documentData,
        IQueryBus queries,
        IRelationshipStore relationshipData,
        ILedgerSynchronization synchronization,
        BrainProfiles Profiles,
        MemoryRecall RecallQueries,
        Catalog Catalog,
        DocumentLibrary Documents,
        BeliefRevision Beliefs,
        DiscoveryQueue discoveryQueue)
    {
        this.commands = commands;
        this.conversationData = conversationData;
        this.discoveryData = discoveryData;
        this.documentData = documentData;
        this.queries = queries;
        this.relationshipData = relationshipData;
        this.synchronization = synchronization;
        this.Profiles = Profiles;
        this.RecallQueries = RecallQueries;
        this.Catalog = Catalog;
        this.Documents = Documents;
        this.Beliefs = Beliefs;
        this.discoveryQueue = discoveryQueue;
    }
}
