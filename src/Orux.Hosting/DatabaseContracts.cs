using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class SqliteDatabase
{
    internal Orux.Application.ICommandBus Commands => writer.Commands;

    internal Orux.Application.IQueryBus Queries => writer.Queries;

    internal LedgerRunStore RunStore => runtime.RunStore;
    internal SqliteUnitOfWork UnitOfWork => new(storage.Writer);

    /// <summary>Gets the handler for run lookups and cancellations.</summary>
    public IRunAdmission Admission => Runs;

    /// <summary>Gets the scheduler and recovery contract.</summary>
    public IRunDispatch Dispatch => Runs;

    /// <summary>Gets the handler for human decisions.</summary>
    public IHumanInteractions Interactions => Runs;

    /// <summary>Gets the session query and command contracts.</summary>
    public ISessionStore SessionStore => Sessions;

    /// <summary>Gets the execution history and evidence reader.</summary>
    public IExecutionRecords ExecutionRecords => Records;

    /// <summary>Gets the handler for child workflow calls.</summary>
    public IWorkflowInvocations Invocations => Calls;

    /// <summary>Gets the workflow block state contract.</summary>
    public IBlockState BlockState => Blocks;

    /// <summary>Gets the governed tool and resource contracts.</summary>
    public IToolOperations ToolOperations => Tools;

    internal BudgetPolicy Budget => runtime.Budget;
    internal GrantAuthority Access => runtime.Access;
    internal DocumentLibrary Documents => runtime.Documents;
    internal LedgerSessions Sessions => runtime.Sessions;
    internal LedgerToolOperations Tools => runtime.Tools;
    internal LedgerBlockState Blocks => runtime.Blocks;
    internal LedgerExecutionRecords Records => runtime.Records;
    internal EventIngressStore Events => runtime.Events;
    internal WorkflowCalls Calls => runtime.Calls;
    internal LedgerRunLifecycle Runs => runtime.Runs;
    internal EffortHistory Effort => runtime.Effort;
    internal MemoryRecallIndex Memory => runtime.Memory;
    internal ConversationAttention Attention => runtime.Attention;
    internal DiscoveryCycle Discovery => runtime.Discovery;
    internal LedgerConversation Conversation => runtime.Conversation;
    internal BrainComposition Brain => runtime.Brain;
    internal LearningComposition Learning => runtime.Learning;
}
