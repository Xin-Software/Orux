using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class EffortHistory : IEffortHistoryProjection
{
    private readonly LedgerSession writer;
    private readonly Func<BrainProfiles> getProfiles;
    private readonly Func<ActivationContext> getActivation;
    private readonly WorkflowCalls Calls;
    private readonly Catalog Catalog;
    private readonly Func<DiscoveryCycle> getDiscovery;
    private readonly DocumentLibrary Documents;
    private readonly Func<PersonalLearning> getPersonal;
    private readonly ExecutionLimits Limits;
    private readonly Func<MemoryRecallIndex> getMemory;
    private readonly LedgerAccounting accounting;

    internal EffortHistory(
        LedgerSession writer,
        Func<BrainProfiles> getProfiles,
        Func<ActivationContext> getActivation,
        WorkflowCalls Calls,
        Catalog Catalog,
        Func<DiscoveryCycle> getDiscovery,
        DocumentLibrary Documents,
        Func<PersonalLearning> getPersonal,
        ExecutionLimits Limits,
        Func<MemoryRecallIndex> getMemory,
        LedgerAccounting accounting)
    {
        this.writer = writer;
        this.getProfiles = getProfiles;
        this.getActivation = getActivation;
        this.Calls = Calls;
        this.Catalog = Catalog;
        this.getDiscovery = getDiscovery;
        this.Documents = Documents;
        this.getPersonal = getPersonal;
        this.Limits = Limits;
        this.getMemory = getMemory;
        this.accounting = accounting;
    }

    internal BrainProfiles Profiles => getProfiles();
    private ActivationContext Activation => getActivation();
    internal DiscoveryCycle Discovery => getDiscovery();
    private PersonalLearning Personal => getPersonal();
    internal MemoryRecallIndex Memory => getMemory();
}
