
namespace Orux.Persistence.Sqlite;

internal sealed class LearningComposition
{
    internal BeliefRevision Beliefs { get; }
    internal ReferenceCollection ResearchQueries { get; }
    internal ExperimentReviews Experiments { get; }
    internal ReviewQueue Reviews { get; }
    internal ActivationContext Activation { get; }
    internal ReflectionEvidence ReflectionEvidence { get; }
    internal LearningChanges Changes { get; }
    internal PersonalLearning Personal { get; }
    internal ProcedureAuthority Procedures { get; }
    internal PublicationPolicy Publications { get; }

    internal static Orux.Core.IWorkflowDefinitions CreateDefinitions(
        SqliteWriteContext writer,
        ExecutionComposition runtime) => new SqliteWorkflowDefinitions(
            writer,
            (item, file) => runtime.Learning.Publications.CheckPublication(item, file),
            file => runtime.Learning.Procedures.CommitProcedure(file));

    internal LearningComposition(
        ExecutionComposition runtime,
        SqliteWriteContext writer,
        bool captureEvidence)
    {
        Beliefs = new(
            writer,
            runtime.Catalog);
        ResearchQueries = new(
            writer);
        Experiments = new(
            writer,
            runtime.Catalog,
            runtime.Discovery,
            () => runtime.Brain.PromiseLedger);
        Reviews = new(
            writer,
            Experiments);
        Activation = new(
            writer,
            Experiments);
        ReflectionEvidence = new(
            writer,
            runtime.Calls,
            runtime.Catalog,
            runtime.Records,
            runtime.Runs,
            captureEvidence);
        Changes = new(
            writer,
            runtime.Discovery,
            runtime.Documents,
            runtime.Effort,
            runtime.Memory);
        Personal = new(
            writer,
            runtime.Discovery,
            runtime.Documents,
            runtime.Effort,
            ResearchQueries,
            Changes);
        Procedures = new(
            writer,
            runtime.Access,
            runtime.Catalog,
            runtime.Definitions,
            () => runtime.Brain.Journal);
        Publications = new(
            writer,
            runtime.Access,
            runtime.Catalog,
            Procedures);
    }
}
