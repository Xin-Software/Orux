namespace Orux.Core.Storage;

internal abstract class RecallAmbiguitiesMap
{
    internal abstract int InsertTraceRecall(string attempt, string root, string digest);
}
