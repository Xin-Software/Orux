using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application.Ledger;

internal sealed class LedgerSession
{
    internal LedgerStorage Storage { get; }
    internal object Sync => Storage.Sync;

    internal LedgerSession(LedgerStorage storage) => Storage = storage;

    internal IBrainStore Brain => Storage.Brain;
    internal ICheckpointStore Checkpoint => Storage.Checkpoint;
    internal IContextStore Context => Storage.Context;
    internal IConversationStore Conversation => Storage.Conversation;
    internal IDiscoveryStore Discovery => Storage.Discovery;
    internal IDispatchStore Dispatch => Storage.Dispatch;
    internal IDocumentStore Document => Storage.Document;
    internal IExecutionStore Execution => Storage.Execution;
    internal IGrantStore Grant => Storage.Grant;
    internal IMemoryStore Memory => Storage.Memory;
    internal IPromiseStore Promise => Storage.Promise;
    internal IRelationshipStore Relationship => Storage.Relationship;
    internal ISessionStateStore Session => Storage.Session;
    internal ITaskStore Task => Storage.Task;
    internal IUsageStore Usage => Storage.Usage;
    internal IWorkflowStore Workflow => Storage.Workflow;

    internal void Changed(string run) => Storage.Changed(run);
    internal void AfterCommit(Action action) => Storage.AfterCommit(action);

    internal void ChildProjectionChanged(string run) => Storage.ChildProjectionChanged(run);
    internal void DescendantProjectionChanged(string run) =>
        Storage.DescendantProjectionChanged(run);
    internal void SessionQueueChanged(string run) => Storage.SessionQueueChanged(run);
    internal string BudgetRoot(string run) => Storage.BudgetRoot(run);
    internal void SharedCallBudgetChanged(string run) => Storage.SharedCallBudgetChanged(run);

    internal ICommandBus Commands { get; private set; } = null!;
    internal IQueryBus Queries { get; private set; } = null!;

    internal void Connect(IServiceProvider services)
    {
        Commands = services.GetRequiredService<ICommandBus>();
        Queries = services.GetRequiredService<IQueryBus>();
    }
}

internal sealed record EvidencePolicy(bool Capture);
