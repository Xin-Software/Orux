namespace Orux.Application.Persistence;

/// <summary>Reads checkpoint projections.</summary>
public interface ICheckpointReader
{
    /// <summary>Gets body by run.</summary>
    string? GetBodyByRun(string run);
    /// <summary>Gets receipt.</summary>
    string? GetReceipt(string run, string visit);
}

/// <summary>Persists checkpoint changes in the command transaction.</summary>
public interface ICheckpointStore : ICheckpointReader
{
    /// <summary>Inserts operation receipts data for receipt.</summary>
    int InsertReceipt(string run, string visit, string body);

    /// <summary>Rejects a duplicate initial checkpoint or a stale replacement.</summary>
    bool Save(WorkflowCheckpoint checkpoint);
}
