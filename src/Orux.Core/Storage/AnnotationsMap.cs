namespace Orux.Core.Storage;

internal abstract class AnnotationsMap
{
    internal sealed class AnnotationsRow
    {
        internal long Seq { get; init; }
        internal string Actor { get; init; } = null!;
        internal string Note { get; init; } = null!;
    }

    internal abstract List<AnnotationsRow> Annotations(string run);
    internal abstract object? ReadAnnotate(string run);
    internal abstract int InsertAnnotate(string run, long seq, string actor, string note);
}
