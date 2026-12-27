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
    object? GetBodyByVersion(string version);
    /// <summary>Returns callable available for procedure trials.</summary>
    List<CallableAvailableProjection> CallableAvailable(
        string parent,
        string binding);
    /// <summary>Returns commit procedure for procedure decisions.</summary>
    List<CommitProcedureProjection> CommitProcedure(
        string fileId,
        string version);
    /// <summary>Gets fingerprint by run.</summary>
    object? GetFingerprintByRun(string run);
    /// <summary>Reads procedure decisions data for procedure committed.</summary>
    long? ReadProcedureCommitted(string run);
    /// <summary>Reads procedure decisions data for publishing procedure.</summary>
    long? ReadPublishingProcedure(string run);
    /// <summary>Reads procedure decisions data for stage procedure.</summary>
    object? ReadStageProcedure(
        string run,
        string fileId,
        string grant,
        string version);
    /// <summary>Returns complete publication for pending publications.</summary>
    List<CompletePublicationProjection> CompletePublication(
        string fileId,
        string version);
    /// <summary>Returns compare publication for managed publications.</summary>
    List<ComparePublicationProjection> ComparePublication(
        string? id,
        string? version);
    /// <summary>Returns history versions for workflow history.</summary>
    List<string> HistoryVersions(string id);
    /// <summary>Checks whether the workflow history is published.</summary>
    long? IsPublished(string id, string version);
}

/// <summary>Persists workflow changes in the command transaction.</summary>
public interface IWorkflowStore : IWorkflowReader
{
    /// <summary>Loads the revision without materializing the design.</summary>
    WorkflowRevision Load(string id);
    /// <summary>Saves the design with the next global revision.</summary>
    WorkflowDraft Save(WorkflowRevision current, string? basis, JsonElement design);
    /// <summary>Returns discard for workflow drafts.</summary>
    int Discard(string id, long revision);
    /// <summary>Returns remove for workflow files.</summary>
    int Remove(string id);
    /// <summary>Records definition.</summary>
    int SetPublishedFile(string fileId, string version, string path);
    /// <summary>Records definition.</summary>
    int StoreDefinition(string version, string fileId, string body);
    /// <summary>Inserts procedure trials data for permit trial.</summary>
    int InsertPermitTrial(
        string parent,
        string binding,
        string grantId,
        bool creation);
    /// <summary>Inserts procedure decisions data for prepare procedure.</summary>
    int InsertPrepareProcedure(
        string run,
        string workflow,
        string grantId,
        string fingerprint,
        string decision);
    /// <summary>Updates procedure decisions data for commit procedure.</summary>
    int UpdateCommitProcedure(string run);
    /// <summary>Deletes pending publications data for clear publication.</summary>
    int DeleteClearPublication(string id);
    /// <summary>Deletes pending publications data for discard unpublished.</summary>
    int DeleteDiscardUnpublished();
    /// <summary>Inserts pending publications data for stage publication.</summary>
    int InsertStagePublication(
        string fileId,
        string version,
        string previous,
        long revision,
        string design,
        string author,
        string rationale,
        string evidence,
        string created);
    /// <summary>Inserts managed publications data for complete publication.</summary>
    int InsertCompletePublication(string fileId);
    /// <summary>Records definition.</summary>
    int RecordPublication(string fileId, string version, string published);
}
