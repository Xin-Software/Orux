using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed class LedgerSession
{
    internal LedgerStorage Storage { get; }
    internal object Sync => Storage.Sync;

    internal LedgerSession(LedgerStorage storage, Catalog catalog)
    {
        Storage = storage;
        Brain = new(this);
        Checkpoint = new(this);
        Document = new(this);
        Execution = new(this);
        Grant = new(this);
        Memory = new(this);
        Promise = new(this);
        Session = new(this, catalog);
        Usage = new(this);
        Workflow = new(this);
    }

    internal BrainStore Brain { get; }
    internal CheckpointStore Checkpoint { get; }
    internal ContextTables Context => Storage.Context;
    internal ConversationTables Conversation => Storage.Conversation;
    internal DiscoveryTables Discovery => Storage.Discovery;
    internal DispatchTables Dispatch => Storage.Dispatch;
    internal DocumentStore Document { get; }
    internal ExecutionStore Execution { get; }
    internal GrantStore Grant { get; }
    internal MemoryStore Memory { get; }
    internal PromiseStore Promise { get; }
    internal RelationshipTables Relationship => Storage.Relationship;
    internal SessionStore Session { get; }
    internal TaskTables Task => Storage.Task;
    internal UsageStore Usage { get; }
    internal WorkflowStore Workflow { get; }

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
