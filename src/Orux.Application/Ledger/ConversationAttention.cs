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
    private readonly DecisionJournal Journal;
    private readonly Catalog Catalog;
    private readonly LedgerConversation Conversation;
    private readonly ProcedureAuthority Procedures;
    private readonly ExecutionLimits Limits;
    private readonly MemoryRecallIndex Memory;
    private readonly DiscoveryQueue discoveryQueue;

    internal ConversationAttention(
        ICommandBus commands,
        IConversationStore conversationData,
        IPromiseReader promiseData,
        IQueryBus queries,
        ITransactionPreview preview,
        ILedgerSynchronization synchronization,
        IUsageStore usageData,
        DecisionJournal Journal,
        Catalog Catalog,
        LedgerConversation Conversation,
        ProcedureAuthority Procedures,
        ExecutionLimits Limits,
        MemoryRecallIndex Memory,
        DiscoveryQueue discoveryQueue)
    {
        this.commands = commands;
        this.conversationData = conversationData;
        this.promiseData = promiseData;
        this.queries = queries;
        this.preview = preview;
        this.synchronization = synchronization;
        this.usageData = usageData;
        this.Journal = Journal;
        this.Catalog = Catalog;
        this.Conversation = Conversation;
        this.Procedures = Procedures;
        this.Limits = Limits;
        this.Memory = Memory;
        this.discoveryQueue = discoveryQueue;
    }
}
