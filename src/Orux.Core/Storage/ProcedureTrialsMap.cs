namespace Orux.Core.Storage;

internal abstract class ProcedureTrialsMap
{
    internal sealed class CallableAvailableRow
    {
        internal string GrantId { get; init; } = null!;
        internal bool Creation { get; init; }
    }

    internal abstract List<CallableAvailableRow> CallableAvailable(
        string parent,
        string binding);
    internal abstract int InsertPermitTrial(
        string parent,
        string binding,
        string grantId,
        bool creation);
}
