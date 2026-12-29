using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class MemoryRecallIndex : IMemoryRecallIndexProjection
{
    private readonly LedgerSession writer;
    private readonly Func<BrainProfiles> getProfiles;
    private readonly Func<ActivationContext> getActivation;
    private readonly Func<MemoryRecall> getRecallQueries;
    private readonly Catalog Catalog;
    private readonly Func<DiscoveryCycle> getDiscovery;
    private readonly DocumentLibrary Documents;
    private readonly Func<BeliefRevision> getBeliefs;
    private readonly Func<LearningChanges> getChanges;
    private readonly Func<PersonalLearning> getPersonal;

    internal MemoryRecallIndex(
        LedgerSession writer,
        Func<BrainProfiles> getProfiles,
        Func<ActivationContext> getActivation,
        Func<MemoryRecall> getRecallQueries,
        Catalog Catalog,
        Func<DiscoveryCycle> getDiscovery,
        DocumentLibrary Documents,
        Func<BeliefRevision> getBeliefs,
        Func<LearningChanges> getChanges,
        Func<PersonalLearning> getPersonal)
    {
        this.writer = writer;
        this.getProfiles = getProfiles;
        this.getActivation = getActivation;
        this.getRecallQueries = getRecallQueries;
        this.Catalog = Catalog;
        this.getDiscovery = getDiscovery;
        this.Documents = Documents;
        this.getBeliefs = getBeliefs;
        this.getChanges = getChanges;
        this.getPersonal = getPersonal;
    }

    private BrainProfiles Profiles => getProfiles();
    private ActivationContext Activation => getActivation();
    private MemoryRecall RecallQueries => getRecallQueries();
    private DiscoveryCycle Discovery => getDiscovery();
    private BeliefRevision Beliefs => getBeliefs();
    private LearningChanges Changes => getChanges();
    private PersonalLearning Personal => getPersonal();
}
