namespace Orux.Core.Storage;

/// <summary>Defines storage operations for execution catalog.</summary>
public abstract class ExecutionCatalogMap
{
    /// <summary>Reads execution catalog data for record environments.</summary>
    public abstract object? ReadRecordEnvironments();
    /// <summary>Inserts execution catalog data for record environments.</summary>
    public abstract int InsertRecordEnvironments(string? resources);
}
