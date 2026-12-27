namespace Orux.Core.Storage;

/// <summary>Defines storage operations for retired contexts.</summary>
public abstract class RetiredContextsMap
{
    /// <summary>Updates retired contexts data for retire contexts.</summary>
    public abstract int UpdateRetireContexts(string root);
}
