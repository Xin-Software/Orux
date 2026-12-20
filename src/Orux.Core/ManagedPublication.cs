namespace Orux.Core;

internal sealed record ManagedPublication(string Author, string Rationale, string Evidence);

internal interface IManagedPublications
{
    void DiscardUnpublished();

    WorkflowDraft Publish(
        DefinitionFile file,
        WorkflowDraft draft,
        ManagedPublication publication,
        Action replace
    );
}
