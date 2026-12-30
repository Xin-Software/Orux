using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class ConversationAttention
{
    private readonly ICommandBus commands;
    private readonly IConversationStore conversationData;
    private readonly IQueryBus queries;
    private readonly ITransactionPreview preview;
    private readonly IUsageStore usageData;
    private readonly DecisionJournal Journal;
    private readonly Catalog Catalog;
    private readonly ExecutionLimits Limits;
    private readonly MemoryRecallIndex Memory;
    private readonly DiscoveryQueue discoveryQueue;
    private readonly ConversationAttentionReader attentionReader;
    private readonly ProcedureAuthorityReader authorityReader;
    private readonly ConversationReader conversationReader;

    internal ConversationAttention(
        ICommandBus commands,
        IConversationStore conversationData,
        IQueryBus queries,
        ITransactionPreview preview,
        IUsageStore usageData,
        DecisionJournal Journal,
        Catalog Catalog,
        ExecutionLimits Limits,
        MemoryRecallIndex Memory,
        DiscoveryQueue discoveryQueue,
        ConversationAttentionReader attentionReader,
        ProcedureAuthorityReader authorityReader,
        ConversationReader conversationReader)
    {
        this.commands = commands;
        this.conversationData = conversationData;
        this.queries = queries;
        this.preview = preview;
        this.usageData = usageData;
        this.Journal = Journal;
        this.Catalog = Catalog;
        this.Limits = Limits;
        this.Memory = Memory;
        this.discoveryQueue = discoveryQueue;
        this.attentionReader = attentionReader;
        this.authorityReader = authorityReader;
        this.conversationReader = conversationReader;
    }
}
