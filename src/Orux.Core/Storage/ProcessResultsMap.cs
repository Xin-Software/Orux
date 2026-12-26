namespace Orux.Core.Storage;

internal abstract class ProcessResultsMap
{
    internal abstract int InsertSettleProcess(
        string call,
        string environment,
        string? workspace,
        string access,
        int? exitCode,
        string? error);
}
