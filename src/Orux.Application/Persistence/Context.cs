namespace Orux.Application.Persistence;

/// <summary>Reads context projections.</summary>
public interface IContextReader
{
    /// <summary>Loads the branch identity and any declaration failure.</summary>
    SessionContext? Load(string id);
    /// <summary>Checks for matching identifier records in contexts.</summary>
    bool HasId(string run);
    /// <summary>Can stage checkpoint.</summary>
    bool CanStageCheckpoint(string run);
    /// <summary>Returns collect changes for context values.</summary>
    List<CollectChangesProjection> CollectChanges(
        string source,
        string destination);
    /// <summary>Reads context values data for context.</summary>
    string? ReadContext(string context, string name);
    /// <summary>Schema for.</summary>
    string? SchemaFor(string run, string? vKey);
    /// <summary>Returns merge contexts for reconciled.</summary>
    List<MergeContextsProjection> MergeContexts(string source);
    /// <summary>Is published.</summary>
    bool IsPublished(string root);
}

/// <summary>Persists context changes in the command transaction.</summary>
public interface IContextStore : IContextReader
{
    /// <summary>Ensures the persistent context exists.</summary>
    void EnsureRoot(string id);

    /// <summary>Copies the parent snapshot into a new or refreshed branch.</summary>
    void Snapshot(SessionContext branch);

    /// <summary>Records an incompatible variable declaration.</summary>
    void RejectDeclaration(string run, string name);

    /// <summary>Publishes a new immutable revision and advances its reference together.</summary>
    void SetValue(string context, string name, string schema, string value);

    /// <summary>Removes the released tree and clears its transient receipts.</summary>
    void Retire(string root);

    /// <summary>Records all branch outcomes and publishes only successful merges.</summary>
    void Save(ContextMerge merge, string[] sources);
}
