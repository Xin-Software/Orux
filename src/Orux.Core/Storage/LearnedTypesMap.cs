namespace Orux.Core.Storage;

internal abstract class LearnedTypesMap
{
    internal abstract long? HasName(string name);
    internal abstract int InsertLearnType(string name, string origin);
}
