using Orux.Core;

namespace Orux.Application;

public abstract partial class ApplicationLedger
{
    /// <summary>Gets the command bus for this database.</summary>
    public ICommandBus Commands => Resolve<ICommandBus>();

    /// <summary>Gets the read bus for this application instance.</summary>
    public IQueryBus Queries => Resolve<IQueryBus>();

    internal ILedgerTransaction UnitOfWork => storage.Transactions;

    /// <summary>Gets the handler for run lookups and cancellations.</summary>
    public IRunAdmission Admission => Resolve<RunAdmission>();

    /// <summary>Gets the scheduler and recovery contract.</summary>
    public IRunDispatch Dispatch => Resolve<RunDispatch>();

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
    internal SessionOperations Sessions => Resolve<SessionOperations>();
    /// <summary>Gets the tools.</summary>
    internal ToolOperations Tools => Resolve<ToolOperations>();
    internal BlockState Blocks => Resolve<BlockState>();
    /// <summary>Gets the records.</summary>
    internal ExecutionRecords Records => Resolve<ExecutionRecords>();
    /// <summary>Gets the events.</summary>
    public EventIngressStore Events => Resolve<EventIngressStore>();
    internal WorkflowCalls Calls => Resolve<WorkflowCalls>();
    internal EffortHistory Effort => Resolve<EffortHistory>();
    internal MemoryRecallIndex Memory => Resolve<MemoryRecallIndex>();
    internal ConversationAttention Attention => Resolve<ConversationAttention>();
    internal DiscoveryCycle Discovery => Resolve<DiscoveryCycle>();
    internal LedgerConversation Conversation => Resolve<LedgerConversation>();
}
