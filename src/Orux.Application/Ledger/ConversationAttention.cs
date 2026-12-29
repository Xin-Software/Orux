using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class ConversationAttention : IConversationAttentionProjection
{
    private readonly LedgerSession writer;
    private readonly Func<DecisionJournal> getJournal;
    private readonly Catalog Catalog;
    private readonly LedgerConversation Conversation;
    private readonly Func<DiscoveryCycle> getDiscovery;
    private readonly Func<LearningChanges> getChanges;
    private readonly Func<ProcedureAuthority> getProcedures;
    private readonly ExecutionLimits Limits;
    private readonly MemoryRecallIndex Memory;

    internal ConversationAttention(
        LedgerSession writer,
        Func<DecisionJournal> getJournal,
        Catalog Catalog,
        LedgerConversation Conversation,
        Func<DiscoveryCycle> getDiscovery,
        Func<LearningChanges> getChanges,
        Func<ProcedureAuthority> getProcedures,
        ExecutionLimits Limits,
        MemoryRecallIndex Memory)
    {
        this.writer = writer;
        this.getJournal = getJournal;
        this.Catalog = Catalog;
        this.Conversation = Conversation;
        this.getDiscovery = getDiscovery;
        this.getChanges = getChanges;
        this.getProcedures = getProcedures;
        this.Limits = Limits;
        this.Memory = Memory;
    }

    internal DecisionJournal Journal => getJournal();
    private DiscoveryCycle Discovery => getDiscovery();
    private LearningChanges Changes => getChanges();
    private ProcedureAuthority Procedures => getProcedures();
}
