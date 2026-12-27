namespace Orux.Core.Storage;

/// <summary>Defines storage operations for process results.</summary>
public abstract class ProcessResultsMap
{
    /// <summary>Inserts process results data for settle process.</summary>
    public abstract int InsertSettleProcess(
        string call,
        string environment,
        string? workspace,
        string access,
        int? exitCode,
        string? error);
}
