namespace Orux.Application.Persistence;

/// <summary>Reads context projections.</summary>
public interface IContextReader
{
    /// <summary>Gets error by identifier.</summary>
    object? GetErrorById(string run);
    /// <summary>Gets parent by identifier.</summary>
    object? GetParentById(string source);
    /// <summary>Checks for matching identifier records in contexts.</summary>
    long? HasId(string run);
    /// <summary>Reads contexts data for stage checkpoint.</summary>
    long? ReadStageCheckpoint(string run);
    /// <summary>Returns collect changes for context values.</summary>
    List<CollectChangesProjection> CollectChanges(
        string source,
        string destination);
    /// <summary>Reads context values data for context.</summary>
    object? ReadContext(string context, string name);
    /// <summary>Reads context values data for declare.</summary>
    object? ReadDeclare(string run, string? vKey);
    /// <summary>Returns merge contexts for reconciled.</summary>
    List<MergeContextsProjection> MergeContexts(string source);
    /// <summary>Reads reconciled data for publish context.</summary>
    long? ReadPublishContext(string root);
}

/// <summary>Persists context changes in the command transaction.</summary>
public interface IContextStore : IContextReader
{
    /// <summary>Inserts contexts data for acquire context.</summary>
    int InsertAcquireContext(string id);
    /// <summary>Inserts contexts data for derive.</summary>
    int InsertDeriveContexts(string id, string parent);
    /// <summary>Updates contexts data for declare.</summary>
    int UpdateDeclare(string run, string? error);
    /// <summary>Updates contexts data for derive.</summary>
    int UpdateDerive(string id);
    /// <summary>Inserts revisions data for write context.</summary>
    int WriteContextRevision(string schemaText, string value);
    /// <summary>Deletes context values data for derive.</summary>
    int DeleteDerive(string id);
    /// <summary>Inserts context values data for derive.</summary>
    int InsertDeriveContextValues(string context, string parent);
    /// <summary>Inserts context values data for write context.</summary>
    int WriteContextValue(string context, string name);
    /// <summary>Updates retired contexts data for retire contexts.</summary>
    int UpdateRetireContexts(string root);

    /// <summary>Records all branch outcomes and publishes only successful merges.</summary>
    void Save(ContextMerge merge, string[] sources);
}
