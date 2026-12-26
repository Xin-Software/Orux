namespace Orux.Core.Storage;

internal abstract class ChildSessionsMap
{
    internal sealed class ChildSessionsRow
    {
        internal string? Environment { get; init; }
        internal string Name { get; init; } = null!;
        internal string Session { get; init; } = null!;
        internal bool Closed { get; init; }
    }

    internal abstract List<ChildSessionsRow> ChildSessions(string parent);
    internal abstract long? HasSession(string sessionId);
    internal abstract long? ReadChildSessions(string child, string parent);
    internal abstract object? ReadChildSessionsSession(string parent, string close);
    internal abstract long? ReadDelegatedReadOnly(string id);
    internal abstract long? ReadValidateChildAccess(
        string session,
        string? directory,
        bool readOnly);
    internal abstract long? ReadValidateChildAccessSession(string session);
    internal abstract object? ReadWorkspaceDirectory(string id);
    internal abstract int InsertDelegateSession(
        string parent,
        string name,
        string session,
        string? directory,
        bool readonlyArg);
    internal abstract int UpdateChildSessions(string child);
}
