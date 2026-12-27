namespace Orux.Core.Storage;

/// <summary>Defines storage operations for revisions.</summary>
public abstract class RevisionsMap
{
    /// <summary>Inserts revisions data for write context.</summary>
    public abstract int InsertWriteContext(string schemaText, string value);
}
