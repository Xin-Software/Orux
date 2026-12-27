namespace Orux.Core.Storage;

/// <summary>Defines storage operations for operation receipts.</summary>
public abstract class OperationReceiptsMap
{
    /// <summary>Gets receipt.</summary>
    public abstract object? GetReceipt(string run, string visit);
    /// <summary>Inserts operation receipts data for receipt.</summary>
    public abstract int InsertReceipt(string run, string visit, string body);
}
