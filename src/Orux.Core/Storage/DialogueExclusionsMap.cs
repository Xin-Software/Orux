namespace Orux.Core.Storage;

/// <summary>Defines storage operations for dialogue exclusions.</summary>
public abstract class DialogueExclusionsMap
{
    /// <summary>Inserts dialogue exclusions data for attend.</summary>
    public abstract int InsertAttend(string eventArg);
}
