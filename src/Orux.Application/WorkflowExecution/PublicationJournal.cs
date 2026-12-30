using Orux.Core;

namespace Orux.Application.WorkflowExecution;

internal sealed class PublicationJournal(
    IWorkflowStore workflowData,
    PublicationPolicy publications,
    ProcedureAuthority procedures)
{
    internal int StagePublication(
        DefinitionFile file,
        WorkflowDraft draft,
        ManagedPublication publication)
    {
        publications.CheckPublication(publication, file);
        return workflowData.StagePublication(file, draft, publication);
    }

    internal int ClearPublication(string id) =>
        workflowData.ClearPublication(id);

    internal WorkflowDraft? CompletePublication(DefinitionFile file)
    {
        WorkflowDraft? pending = workflowData.PendingDraft(file.Id, file.Version);
        if (pending == null)
            return null;
        workflowData.CompleteAudit(file.Id);
        procedures.CommitProcedure(file);
        ClearPublication(file.Id);
        return workflowData.WriteDraft(file.Id, pending.Revision, file.Version, pending.Design);
    }
}
