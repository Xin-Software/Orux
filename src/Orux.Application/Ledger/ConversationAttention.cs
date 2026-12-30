using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class ConversationAttention : IConversationAttentionProjection
{
    private readonly ICommandBus commands;
    private readonly IConversationStore conversationData;
    private readonly IPromiseReader promiseData;
    private readonly IQueryBus queries;
    private readonly ITransactionPreview preview;
    private readonly ILedgerSynchronization synchronization;
    private readonly IUsageStore usageData;
    private readonly Func<DecisionJournal> getJournal;
    private readonly Catalog Catalog;
    private readonly LedgerConversation Conversation;
    private readonly Func<DiscoveryCycle> getDiscovery;
    private readonly ProcedureAuthority Procedures;
    private readonly ExecutionLimits Limits;
    private readonly MemoryRecallIndex Memory;

    internal ConversationAttention(
        ICommandBus commands,
        IConversationStore conversationData,
        IPromiseReader promiseData,
        IQueryBus queries,
        ITransactionPreview preview,
        ILedgerSynchronization synchronization,
        IUsageStore usageData,
        Func<DecisionJournal> getJournal,
        Catalog Catalog,
        LedgerConversation Conversation,
        Func<DiscoveryCycle> getDiscovery,
        ProcedureAuthority Procedures,
        ExecutionLimits Limits,
        MemoryRecallIndex Memory)
    {
        this.commands = commands;
        this.conversationData = conversationData;
        this.promiseData = promiseData;
        this.queries = queries;
        this.preview = preview;
        this.synchronization = synchronization;
        this.usageData = usageData;
        this.getJournal = getJournal;
        this.Catalog = Catalog;
        this.Conversation = Conversation;
        this.getDiscovery = getDiscovery;
        this.Procedures = Procedures;
        this.Limits = Limits;
        this.Memory = Memory;
    }

    internal DecisionJournal Journal => getJournal();
    private DiscoveryCycle Discovery => getDiscovery();
}
