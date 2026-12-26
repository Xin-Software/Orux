namespace Orux.Core.Storage;

internal abstract class ReferenceCitationsMap
{
    internal abstract int InsertCite(string resultId, long revision, string citations);
}
