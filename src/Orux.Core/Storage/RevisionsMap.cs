namespace Orux.Core.Storage;

internal abstract class RevisionsMap
{
    internal abstract int InsertWriteContext(string schemaText, string value);
}
