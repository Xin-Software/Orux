using Orux.Core;

namespace Orux.Application;

public abstract partial class ApplicationLedger
{
    internal ICommandBus Commands => Resolve<ICommandBus>();

    /// <summary>Gets the read bus for this application instance.</summary>
    public IQueryBus Queries => Resolve<IQueryBus>();

    internal ILedgerTransaction UnitOfWork => storage.Transactions;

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

    internal BudgetPolicy Budget => Resolve<BudgetPolicy>();
    /// <summary>Gets the access.</summary>
    public GrantAuthority Access => Resolve<GrantAuthority>();
    internal DocumentLibrary Documents => Resolve<DocumentLibrary>();
    /// <summary>Gets the sessions.</summary>
    public LedgerSessions Sessions => Resolve<LedgerSessions>();
    /// <summary>Gets the tools.</summary>
    public LedgerToolOperations Tools => Resolve<LedgerToolOperations>();
    internal LedgerBlockState Blocks => Resolve<LedgerBlockState>();
    /// <summary>Gets the records.</summary>
    public LedgerExecutionRecords Records => Resolve<LedgerExecutionRecords>();
    /// <summary>Gets the events.</summary>
    public EventIngressStore Events => Resolve<EventIngressStore>();
    internal WorkflowCalls Calls => Resolve<WorkflowCalls>();
    /// <summary>Gets the runs.</summary>
    public LedgerRunLifecycle Runs { get; }
    internal EffortHistory Effort => Resolve<EffortHistory>();
    internal MemoryRecallIndex Memory => Resolve<MemoryRecallIndex>();
    internal ConversationAttention Attention => Resolve<ConversationAttention>();
    internal DiscoveryCycle Discovery => Resolve<DiscoveryCycle>();
    internal LedgerConversation Conversation => Resolve<LedgerConversation>();
}
