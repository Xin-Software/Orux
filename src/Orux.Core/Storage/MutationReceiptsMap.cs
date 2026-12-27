namespace Orux.Core.Storage;

/// <summary>Defines storage operations for mutation receipts.</summary>
public abstract class MutationReceiptsMap
{
    /// <summary>Projects prior mutation data from mutation receipts.</summary>
    public sealed class PriorMutationRow
    {
        /// <summary>Gets the variable.</summary>
        public string Variable { get; init; } = null!;
        /// <summary>Gets the value.</summary>
        public string Value { get; init; } = null!;
    }

    /// <summary>Returns prior mutation for mutation receipts.</summary>
    public abstract List<PriorMutationRow> PriorMutation(string run, string visit);
    /// <summary>Inserts mutation receipts data for assign typed variable.</summary>
    public abstract int InsertAssignTypedVariable(
        string run,
        string visit,
        string? variable,
        string value);
    /// <summary>Updates mutation receipts data for retire contexts.</summary>
    public abstract int UpdateRetireContexts();
}
