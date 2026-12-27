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
    long? HasSession(string id);
    /// <summary>Reads sessions data for protected workflow.</summary>
    long? ReadProtectedWorkflow(string id);
    /// <summary>Gets environment by session.</summary>
    string? GetEnvironmentBySession(string id);
    /// <summary>Gets revision by session.</summary>
    string? GetRevisionBySession(string id);
    /// <summary>Reads sessions data for objective progress.</summary>
    string? ReadObjectiveProgress(string run);
    /// <summary>Reads sessions data for session profile.</summary>
    string? ReadSessionProfile(string id);
    /// <summary>Returns request for sessions.</summary>
    List<string> Request(string session);
    /// <summary>Gets workflow by owner.</summary>
    object? GetWorkflowByOwner(string owner);
    /// <summary>Reads session providers data for record resource.</summary>
    object? ReadRecordResource(string session, string resourceId);
    /// <summary>Returns child sessions for child sessions.</summary>
    List<ChildSessionsProjection> ChildSessions(string parent);
    /// <summary>Checks for matching session records in child sessions.</summary>
    long? HasSessionChildSessions(string sessionId);
    /// <summary>Reads child sessions data for child sessions.</summary>
    long? ReadChildSessions(string child, string parent);
    /// <summary>Reads child sessions data for child sessions session.</summary>
    object? ReadChildSessionsSession(string parent, string close);
    /// <summary>Reads child sessions data for delegated read only.</summary>
    long? ReadDelegatedReadOnly(string id);
    /// <summary>Reads child sessions data for validate child access.</summary>
    long? ReadValidateChildAccess(
        string session,
        string? directory,
        bool readOnly);
    /// <summary>Reads child sessions data for validate child access session.</summary>
    long? ReadValidateChildAccessSession(string session);
    /// <summary>Reads child sessions data for workspace directory.</summary>
    object? ReadWorkspaceDirectory(string id);
    /// <summary>Checks for matching holder records in checkouts.</summary>
    long? HasHolder(string root);
    /// <summary>Returns initialize checkouts for checkouts.</summary>
    List<string> InitializeCheckouts();
    /// <summary>Reads checkouts data for blocking run.</summary>
    object? ReadBlockingRun(string owner, string session);
    /// <summary>Returns acquire for checkout requests.</summary>
    List<string> Acquire(string root);
    /// <summary>Returns status for checkout requests.</summary>
    CheckoutStatus? Status(string root);
}

/// <summary>Persists session changes in the command transaction.</summary>
public interface ISessionStateStore : ISessionStateReader
{
    /// <summary>Returns insert for sessions.</summary>
    void Insert(NewSession session);
    /// <summary>Updates sessions data for publish context.</summary>
    int UpdatePublishContext(string session);
    /// <summary>Sets label.</summary>
    void Save(Session session);
    /// <summary>Loads an owned session for editing.</summary>
    Session? Load(string owner, string id);
    /// <summary>Pins environment.</summary>
    void PinEnvironment(string id, string environment, string revision);
    /// <summary>Marks brain session.</summary>
    void MarkBrainSession(string id);
    /// <summary>Inserts preferences data for set default.</summary>
    int InsertSetDefault(string owner, string? workflow);
    /// <summary>Inserts session providers data for record resource.</summary>
    int InsertRecordResource(string session, string provider, string revision);
    /// <summary>Inserts workspace usage data for reserve workspace write.</summary>
    int InsertReserveWorkspaceWrite(string workspace);
    /// <summary>Updates workspace usage data for reserve workspace write.</summary>
    int UpdateReserveWorkspaceWrite(string workspace, int bytes);
    /// <summary>Inserts child sessions data for delegate session.</summary>
    int InsertDelegateSession(
        string parent,
        string name,
        string session,
        string? directory,
        bool readonlyArg);
    /// <summary>Updates child sessions data for child sessions.</summary>
    int UpdateChildSessions(string child);
    /// <summary>Inserts checkouts data for request.</summary>
    int InsertRequestCheckouts(string resource);
    /// <summary>Updates checkouts data for acquire.</summary>
    int UpdateAcquireCheckouts(string root, string request);
    /// <summary>Updates checkouts data for release.</summary>
    int UpdateRelease(string root);
    /// <summary>Updates checkouts data for release child.</summary>
    int UpdateReleaseChild(string key, string root);
    /// <summary>Deletes checkout requests data for release child.</summary>
    int DeleteReleaseChild(string key, string root);
    /// <summary>Inserts checkout requests data for request.</summary>
    int InsertRequestCheckoutRequests(string root, string resource);
    /// <summary>Updates checkout requests data for acquire.</summary>
    int UpdateAcquireCheckoutRequests(string root);
}
