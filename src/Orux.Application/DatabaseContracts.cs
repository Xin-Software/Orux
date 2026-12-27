using Orux.Core;

namespace Orux.Application;

public abstract partial class ApplicationLedger
{
    internal Orux.Application.ICommandBus Commands => writer.Commands;

    /// <summary>Gets the read bus for this application instance.</summary>
    public Orux.Application.IQueryBus Queries => writer.Queries;

    internal LedgerRunStore RunStore => runtime.RunStore;
    internal IUnitOfWork UnitOfWork => storage.Transactions;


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
    /// <summary>Gets the access.</summary>
    public GrantAuthority Access => runtime.Access;
    internal DocumentLibrary Documents => runtime.Documents;
    /// <summary>Gets the sessions.</summary>
    public LedgerSessions Sessions => runtime.Sessions;
    /// <summary>Gets the tools.</summary>
    public LedgerToolOperations Tools => runtime.Tools;
    internal LedgerBlockState Blocks => runtime.Blocks;
    /// <summary>Gets the records.</summary>
    public LedgerExecutionRecords Records => runtime.Records;
    /// <summary>Gets the events.</summary>
    public EventIngressStore Events => runtime.Events;
    internal WorkflowCalls Calls => runtime.Calls;
    /// <summary>Gets the runs.</summary>
    public LedgerRunLifecycle Runs => runtime.Runs;
    internal EffortHistory Effort => runtime.Effort;
    internal MemoryRecallIndex Memory => runtime.Memory;
    internal ConversationAttention Attention => runtime.Attention;
    internal DiscoveryCycle Discovery => runtime.Discovery;
    internal LedgerConversation Conversation => runtime.Conversation;
    internal BrainComposition Brain => runtime.Brain;
    internal LearningComposition Learning => runtime.Learning;
}
