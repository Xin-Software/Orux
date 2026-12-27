namespace Orux.Core.Storage;

/// <summary>Defines storage operations for annotations.</summary>
public abstract class AnnotationsMap
{
    /// <summary>Projects annotations data from annotations.</summary>
    public sealed class AnnotationsRow
    {
        /// <summary>Gets the sequence number.</summary>
        public long Seq { get; init; }
        /// <summary>Gets the actor.</summary>
        public string Actor { get; init; } = null!;
        /// <summary>Gets the note.</summary>
        public string Note { get; init; } = null!;
    }

    /// <summary>Returns annotations for annotations.</summary>
    public abstract List<AnnotationsRow> Annotations(string run);
    /// <summary>Reads annotations data for annotate.</summary>
    public abstract object? ReadAnnotate(string run);
    /// <summary>Inserts annotations data for annotate.</summary>
    public abstract int InsertAnnotate(string run, long seq, string actor, string note);
}
