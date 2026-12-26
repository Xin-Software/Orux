using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class SqliteDatabase
{
    /// <summary>Gets the handler for root submissions and cancellations.</summary>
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
}
