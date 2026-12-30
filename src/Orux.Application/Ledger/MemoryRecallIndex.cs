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
    private readonly Func<BrainProfiles> getProfiles;
    private readonly MemoryRecall RecallQueries;
    private readonly Catalog Catalog;
    private readonly Func<DiscoveryCycle> getDiscovery;
    private readonly DocumentLibrary Documents;
    private readonly BeliefRevision Beliefs;
    private readonly Func<LearningChanges> getChanges;
    private readonly Func<PersonalLearning> getPersonal;

    internal MemoryRecallIndex(
        ICommandBus commands,
        IConversationReader conversationData,
        IDiscoveryReader discoveryData,
        IDocumentStore documentData,
        IQueryBus queries,
        IRelationshipStore relationshipData,
        ILedgerSynchronization synchronization,
        Func<BrainProfiles> getProfiles,
        MemoryRecall RecallQueries,
        Catalog Catalog,
        Func<DiscoveryCycle> getDiscovery,
        DocumentLibrary Documents,
        BeliefRevision Beliefs,
        Func<LearningChanges> getChanges,
        Func<PersonalLearning> getPersonal)
    {
        this.commands = commands;
        this.conversationData = conversationData;
        this.discoveryData = discoveryData;
        this.documentData = documentData;
        this.queries = queries;
        this.relationshipData = relationshipData;
        this.synchronization = synchronization;
        this.getProfiles = getProfiles;
        this.RecallQueries = RecallQueries;
        this.Catalog = Catalog;
        this.getDiscovery = getDiscovery;
        this.Documents = Documents;
        this.Beliefs = Beliefs;
        this.getChanges = getChanges;
        this.getPersonal = getPersonal;
    }

    private BrainProfiles Profiles => getProfiles();
    private DiscoveryCycle Discovery => getDiscovery();
    private LearningChanges Changes => getChanges();
    private PersonalLearning Personal => getPersonal();
}
