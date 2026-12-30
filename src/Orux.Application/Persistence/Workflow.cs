using System.Text.Json;

namespace Orux.Application.Persistence;

/// <summary>Reads workflow projections.</summary>
public interface IWorkflowReader
{
    /// <summary>Returns draft for workflow drafts.</summary>
    WorkflowDraft? Draft(string id);
    /// <summary>Returns draft identifiers for workflow drafts.</summary>
    List<string> DraftIds();
    /// <summary>Returns published bodies for workflow files.</summary>
    List<string> PublishedBodies();
    /// <summary>Returns files for workflow files.</summary>
    List<WorkflowFileReference> Files();
    /// <summary>Returns callable revisions for workflow revisions.</summary>
    List<string> CallableRevisions();
    /// <summary>Gets body by version.</summary>
    string? GetBodyByVersion(string version);
    /// <summary>Returns callable available for procedure trials.</summary>
    List<CallableAvailableProjection> CallableAvailable(
        string parent,
        string binding);
    /// <summary>Returns commit procedure for procedure decisions.</summary>
    List<CommitProcedureProjection> CommitProcedure(
        string fileId,
        string version);
    /// <summary>Gets fingerprint by run.</summary>
    string? GetFingerprintByRun(string run);
    /// <summary>Is procedure committed.</summary>
    bool IsProcedureCommitted(string run);
    /// <summary>Is publishing procedure.</summary>
    bool IsPublishingProcedure(string run);
    /// <summary>Reads the draft staged for this exact file version.</summary>
    WorkflowDraft? PendingDraft(string fileId, string version);
    /// <summary>Returns compare publication for managed publications.</summary>
    List<ComparePublicationProjection> ComparePublication(
        string? id,
        string? version);
    /// <summary>Returns history versions for workflow history.</summary>
    List<string> HistoryVersions(string id);
    /// <summary>Checks whether the workflow history is published.</summary>
    bool IsPublished(string id, string version);
}

/// <summary>Persists workflow changes in the command transaction.</summary>
public interface IWorkflowStore : IWorkflowReader
{
    /// <summary>Loads the revision without materializing the design.</summary>
    WorkflowRevision Load(string id);
    /// <summary>Saves the design with the next global revision.</summary>
    WorkflowDraft Save(WorkflowRevision current, string? basis, JsonElement design);
    /// <summary>Returns discard for workflow drafts.</summary>
    bool Discard(string id, long revision);
    /// <summary>Returns remove for workflow files.</summary>
    int Remove(string id);
    /// <summary>Permit trial.</summary>
    int PermitTrial(
        string parent,
        string binding,
        string grantId,
        bool creation);
    /// <summary>Prepare procedure.</summary>
    bool PrepareProcedure(
        string run,
        string workflow,
        string grantId,
        string fingerprint,
        string decision);
    /// <summary>Commit decision.</summary>
    void CommitDecision(string run);
    /// <summary>Clear publication.</summary>
    int ClearPublication(string id);
    /// <summary>Discard unpublished.</summary>
    int DiscardUnpublished();
    /// <summary>Stages the design and its audit details before replacing the file.</summary>
    int StagePublication(
        DefinitionFile file,
        WorkflowDraft draft,
        Orux.Application.Workflows.ManagedPublication publication);
    /// <summary>Complete audit.</summary>
    void CompleteAudit(string fileId);

    /// <summary>Stages a procedure and returns its decision when the grant matches.</summary>
    string? StageProcedure(string run, string fileId, string grant, string version);

    /// <summary>Stores the definition with any publication history in one transaction.</summary>
    void WriteDefinition(DefinitionFile file, bool published);
}
