using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class MemoryRecallIndex
{
    private readonly ICommandBus commands;
    private readonly IConversationReader conversationData;
    private readonly IDiscoveryReader discoveryData;
    private readonly IDocumentStore documentData;
    private readonly IQueryBus queries;
    private readonly IRelationshipStore relationshipData;
    private readonly ILedgerSynchronization synchronization;
    private readonly BrainProfiles Profiles;
    private readonly Catalog Catalog;
    private readonly DiscoveryQueue discoveryQueue;
    private readonly RecallIndexReader indexReader;

    internal MemoryRecallIndex(
        ICommandBus commands,
        IConversationReader conversationData,
        IDiscoveryReader discoveryData,
        IDocumentStore documentData,
        IQueryBus queries,
        IRelationshipStore relationshipData,
        ILedgerSynchronization synchronization,
        BrainProfiles Profiles,
        Catalog Catalog,
        DiscoveryQueue discoveryQueue,
        RecallIndexReader indexReader)
    {
        this.commands = commands;
        this.conversationData = conversationData;
        this.discoveryData = discoveryData;
        this.documentData = documentData;
        this.queries = queries;
        this.relationshipData = relationshipData;
        this.synchronization = synchronization;
        this.Profiles = Profiles;
        this.Catalog = Catalog;
        this.discoveryQueue = discoveryQueue;
        this.indexReader = indexReader;
    }
}
