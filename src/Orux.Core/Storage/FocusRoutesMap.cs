namespace Orux.Core.Storage;

/// <summary>Defines storage operations for focus routes.</summary>
public abstract class FocusRoutesMap
{
    /// <summary>Inserts focus routes data for focus conversation.</summary>
    public abstract int InsertFocusConversation(string thread, string focus, string objective);
}
