namespace Orux.Core.Storage;

/// <summary>Defines storage operations for learned types.</summary>
public abstract class LearnedTypesMap
{
    /// <summary>Checks for matching name records in learned types.</summary>
    public abstract long? HasName(string name);
    /// <summary>Inserts learned types data for learn type.</summary>
    public abstract int InsertLearnType(string name, string origin);
}
