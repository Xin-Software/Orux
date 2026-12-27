namespace Orux.Core.Storage;

/// <summary>Defines storage operations for reference citations.</summary>
public abstract class ReferenceCitationsMap
{
    /// <summary>Inserts reference citations data for cite.</summary>
    public abstract int InsertCite(string resultId, long revision, string citations);
}
