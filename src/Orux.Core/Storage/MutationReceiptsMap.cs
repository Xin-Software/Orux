namespace Orux.Core.Storage;

internal abstract class MutationReceiptsMap
{
    internal sealed class PriorMutationRow
    {
        internal string Variable { get; init; } = null!;
        internal string Value { get; init; } = null!;
    }

    internal abstract List<PriorMutationRow> PriorMutation(string run, string visit);
    internal abstract int InsertAssignTypedVariable(
        string run,
        string visit,
        string? variable,
        string value);
    internal abstract int UpdateRetireContexts();
}
