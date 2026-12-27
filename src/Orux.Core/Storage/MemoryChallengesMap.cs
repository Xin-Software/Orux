namespace Orux.Core.Storage;

/// <summary>Defines storage operations for memory challenges.</summary>
public abstract class MemoryChallengesMap
{
    /// <summary>Inserts memory challenges data for index associations.</summary>
    public abstract int InsertIndexAssociations(string target, string source);
}
