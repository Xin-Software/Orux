using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class MemoryQueries(
    SqliteWriteContext writer,
    GrantCommands Access,
    Func<BrainProfiles> getProfiles,
    Func<ActivationQueries> getActivation,
    Func<MemoryRecall> getRecallQueries,
    Catalog Catalog,
    Func<DiscoveryCommands> getDiscovery,
    DocumentQueries Documents,
    EffortQueries Effort,
    Func<BeliefCommands> getBeliefs,
    Func<LearningChanges> getChanges,
    Func<PersonalLearning> getPersonal)
{
    private BrainProfiles Profiles => getProfiles();
    private ActivationQueries Activation => getActivation();
    private MemoryRecall RecallQueries => getRecallQueries();
    private DiscoveryCommands Discovery => getDiscovery();
    private BeliefCommands Beliefs => getBeliefs();
    private LearningChanges Changes => getChanges();
    private PersonalLearning Personal => getPersonal();
}
