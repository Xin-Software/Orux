using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class DiscoveryCycle
{
    private readonly IBrainStore brainData;
    private readonly ICommandBus commands;
    private readonly IDiscoveryStore discoveryData;
    private readonly IQueryBus queries;
    private readonly IRelationshipStore relationshipData;
    private readonly BrainConfiguration Configuration;
    private readonly Catalog Catalog;
    private readonly MemoryRecallIndex Memory;
    private readonly DiscoveryEvidence discoveryEvidence;
    private readonly RunSignals runSignals;
    private readonly DiscoveryQueue discoveryQueue;

    internal DiscoveryCycle(
        IBrainStore brainData,
        ICommandBus commands,
        IDiscoveryStore discoveryData,
        IQueryBus queries,
        IRelationshipStore relationshipData,
        BrainConfiguration Configuration,
        Catalog Catalog,
        MemoryRecallIndex Memory,
        DiscoveryEvidence discoveryEvidence,
        RunSignals runSignals,
        DiscoveryQueue discoveryQueue)
    {
        this.brainData = brainData;
        this.commands = commands;
        this.discoveryData = discoveryData;
        this.queries = queries;
        this.relationshipData = relationshipData;
        this.Configuration = Configuration;
        this.Catalog = Catalog;
        this.Memory = Memory;
        this.discoveryEvidence = discoveryEvidence;
        this.runSignals = runSignals;
        this.discoveryQueue = discoveryQueue;
    }
}
