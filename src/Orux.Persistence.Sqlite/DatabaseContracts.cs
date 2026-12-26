using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class SqliteDatabase
{
    internal SqliteRunStore RunStore => runtime.RunStore;
    internal SqliteUnitOfWork UnitOfWork => new(writer);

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

    internal BudgetQueries Budget => runtime.Budget;
    internal GrantCommands Access => runtime.Access;
    internal DocumentQueries Documents => runtime.Documents;
    internal SessionCommands Sessions => runtime.Sessions;
    internal ToolCommands Tools => runtime.Tools;
    internal BlockCommands Blocks => runtime.Blocks;
    internal ExecutionQueries Records => runtime.Records;
    internal EventCommands Events => runtime.Events;
    internal WorkflowCalls Calls => runtime.Calls;
    internal RunCommands Runs => runtime.Runs;
    internal EffortQueries Effort => runtime.Effort;
    internal MemoryQueries Memory => runtime.Memory;
    internal AttentionCommands Attention => runtime.Attention;
    internal DiscoveryCommands Discovery => runtime.Discovery;
    internal SqliteConversation Conversation => runtime.Conversation;
    internal BrainComposition Brain => runtime.Brain;
    internal LearningComposition Learning => runtime.Learning;
}
