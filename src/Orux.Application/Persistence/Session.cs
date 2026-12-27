using Orux.Core;

namespace Orux.Application.Persistence;

/// <summary>Reads session projections.</summary>
public interface ISessionStateReader
{
    /// <summary>Returns count for sessions.</summary>
    long Count();
    /// <summary>Returns session for sessions.</summary>
    RunSession? Get(Catalog catalog, string owner, string id);
    /// <summary>Returns list for sessions.</summary>
    List<RunSession> List(Catalog catalog, string owner, bool archived);
    /// <summary>Checks for matching session records in sessions.</summary>
    bool HasSession(string id);
    /// <summary>Is workflow protected.</summary>
    bool IsWorkflowProtected(string id);
    /// <summary>Gets environment by session.</summary>
    string? GetEnvironmentBySession(string id);
    /// <summary>Gets revision by session.</summary>
    string? GetRevisionBySession(string id);
    /// <summary>Reads sessions data for objective progress.</summary>
    string? ReadObjectiveProgress(string run);
    /// <summary>Reads sessions data for session profile.</summary>
    string? ReadSessionProfile(string id);
    /// <summary>Gets workflow by owner.</summary>
    string? GetWorkflowByOwner(string owner);
    /// <summary>Reads session providers data for record resource.</summary>
    string? ReadRecordResource(string session, string resourceId);
    /// <summary>Returns child sessions for child sessions.</summary>
    List<ChildSessionsProjection> ChildSessions(string parent);
    /// <summary>Is child session.</summary>
    bool IsChildSession(string sessionId);
    /// <summary>Reads child sessions data for child sessions.</summary>
    bool HasDependants(string child, string parent);
    /// <summary>Reads child sessions data for child sessions session.</summary>
    string? ReadChildSessionsSession(string parent, string close);
    /// <summary>Is read only.</summary>
    bool IsReadOnly(string id);
    /// <summary>Matches workspace.</summary>
    bool MatchesWorkspace(
        string session,
        string? directory,
        bool readOnly);
    /// <summary>Checks whether the delegated session has closed.</summary>
    bool IsClosedChild(string session);
    /// <summary>Reads child sessions data for workspace directory.</summary>
    string? ReadWorkspaceDirectory(string id);
    /// <summary>Checks for matching holder records in checkouts.</summary>
    bool HasHolder(string root);
    /// <summary>Returns initialize checkouts for checkouts.</summary>
    List<string> InitializeCheckouts();
    /// <summary>Reads checkouts data for blocking run.</summary>
    string? ReadBlockingRun(string owner, string session);
    /// <summary>Returns status for checkout requests.</summary>
    CheckoutStatus? Status(string root);
}

/// <summary>Persists session changes in the command transaction.</summary>
public interface ISessionStateStore : ISessionStateReader
{
    /// <summary>Creates a session with its workflow and resource pins.</summary>
    void Add(NewSession session);
    /// <summary>Advance revision.</summary>
    void AdvanceRevision(string session);
    /// <summary>Sets label.</summary>
    void Save(Session session);
    /// <summary>Loads an owned session for editing.</summary>
    Session? Load(string owner, string id);
    /// <summary>Pins environment.</summary>
    void PinEnvironment(string id, string environment, string revision);
    /// <summary>Marks brain session.</summary>
    void MarkBrainSession(string id);
    /// <summary>Set default.</summary>
    void SetDefault(string owner, string? workflow);
    /// <summary>Pin provider.</summary>
    void PinProvider(string session, string provider, string revision);
    /// <summary>Reserves one file within the workspace allowance.</summary>
    bool ReserveWrite(string workspace, int bytes);
    /// <summary>Delegate.</summary>
    void Delegate(
        string parent,
        string name,
        string session,
        string? directory,
        bool readonlyArg);
    /// <summary>Close child.</summary>
    void CloseChild(string child);
    /// <summary>Requests the session and its workspace for a run tree.</summary>
    void RequestCheckout(string root, string session);
    /// <summary>Claims all requests. Returns true only for the first acquisition.</summary>
    bool AcquireCheckout(string root);
    /// <summary>Releases all resources for a run tree.</summary>
    void ReleaseCheckout(string root);
    /// <summary>Releases a delegated session and its request together.</summary>
    void ReleaseChild(string root, string session);
}
