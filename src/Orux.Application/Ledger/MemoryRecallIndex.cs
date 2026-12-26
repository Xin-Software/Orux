using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class MemoryRecallIndex(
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
    private BrainProfiles Profiles => getProfiles();
    private ActivationContext Activation => getActivation();
    private MemoryRecall RecallQueries => getRecallQueries();
    private DiscoveryCycle Discovery => getDiscovery();
    private BeliefRevision Beliefs => getBeliefs();
    private LearningChanges Changes => getChanges();
    private PersonalLearning Personal => getPersonal();
}
