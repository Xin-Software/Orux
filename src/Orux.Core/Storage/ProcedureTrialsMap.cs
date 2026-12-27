namespace Orux.Core.Storage;

/// <summary>Defines storage operations for procedure trials.</summary>
public abstract class ProcedureTrialsMap
{
    /// <summary>Projects callable available data from procedure trials.</summary>
    public sealed class CallableAvailableRow
    {
        /// <summary>Gets the grant identifier.</summary>
        public string GrantId { get; init; } = null!;
        /// <summary>Indicates whether creation applies.</summary>
        public bool Creation { get; init; }
    }

    /// <summary>Returns callable available for procedure trials.</summary>
    public abstract List<CallableAvailableRow> CallableAvailable(
        string parent,
        string binding);
    /// <summary>Inserts procedure trials data for permit trial.</summary>
    public abstract int InsertPermitTrial(
        string parent,
        string binding,
        string grantId,
        bool creation);
}
