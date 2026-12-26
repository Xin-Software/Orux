namespace Orux.Core.Storage;

internal abstract class OperationReceiptsMap
{
    internal abstract object? GetReceipt(string run, string visit);
    internal abstract int InsertReceipt(string run, string visit, string body);
}
