namespace Orux.Core.Storage;

/// <summary>Defines storage operations for child sessions.</summary>
public abstract class ChildSessionsMap
{
    /// <summary>Projects child sessions data from child sessions.</summary>
    public sealed class ChildSessionsRow
    {
        /// <summary>Gets the environment.</summary>
        public string? Environment { get; init; }
        /// <summary>Gets the name.</summary>
        public string Name { get; init; } = null!;
        /// <summary>Gets the session.</summary>
        public string Session { get; init; } = null!;
        /// <summary>Indicates whether closed applies.</summary>
        public bool Closed { get; init; }
    }

    /// <summary>Returns child sessions for child sessions.</summary>
    public abstract List<ChildSessionsRow> ChildSessions(string parent);
    /// <summary>Checks for matching session records in child sessions.</summary>
    public abstract long? HasSession(string sessionId);
    /// <summary>Reads child sessions data for child sessions.</summary>
    public abstract long? ReadChildSessions(string child, string parent);
    /// <summary>Reads child sessions data for child sessions session.</summary>
    public abstract object? ReadChildSessionsSession(string parent, string close);
    /// <summary>Reads child sessions data for delegated read only.</summary>
    public abstract long? ReadDelegatedReadOnly(string id);
    /// <summary>Reads child sessions data for validate child access.</summary>
    public abstract long? ReadValidateChildAccess(
        string session,
        string? directory,
        bool readOnly);
    /// <summary>Reads child sessions data for validate child access session.</summary>
    public abstract long? ReadValidateChildAccessSession(string session);
    /// <summary>Reads child sessions data for workspace directory.</summary>
    public abstract object? ReadWorkspaceDirectory(string id);
    /// <summary>Inserts child sessions data for delegate session.</summary>
    public abstract int InsertDelegateSession(
        string parent,
        string name,
        string session,
        string? directory,
        bool readonlyArg);
    /// <summary>Updates child sessions data for child sessions.</summary>
    public abstract int UpdateChildSessions(string child);
}
