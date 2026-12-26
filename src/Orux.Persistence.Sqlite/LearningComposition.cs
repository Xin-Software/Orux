
namespace Orux.Persistence.Sqlite;

internal sealed class LearningComposition
{
    internal BeliefCommands Beliefs { get; }
    internal ReferenceCommands ResearchQueries { get; }
    internal ExperimentCommands Experiments { get; }
    internal ReviewQueue Reviews { get; }
    internal ActivationQueries Activation { get; }
    internal EvidenceQueries EvidenceQueries { get; }
    internal LearningChanges Changes { get; }
    internal PersonalLearning Personal { get; }
    internal ProcedureCommands Procedures { get; }
    internal PublicationQueries Publications { get; }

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
            runtime.Catalog,
            runtime.Runs);
        ResearchQueries = new(
            writer,
            runtime.Catalog,
            runtime.Documents);
        Experiments = new(
            writer,
            runtime.Catalog,
            runtime.Discovery,
            () => runtime.Brain.Commitments);
        Reviews = new(
            writer,
            Experiments);
        Activation = new(
            writer,
            Experiments);
        EvidenceQueries = new(
            writer,
            runtime.Calls,
            runtime.Catalog,
            runtime.Discovery,
            runtime.Records,
            runtime.Runs,
            captureEvidence,
            Activation);
        Changes = new(
            writer,
            runtime.Attention,
            runtime.Discovery,
            runtime.Documents,
            runtime.Effort,
            runtime.Memory,
            Activation);
        Personal = new(
            writer,
            runtime.Discovery,
            runtime.Documents,
            runtime.Effort,
            ResearchQueries,
            Changes,
            Activation);
        Procedures = new(
            writer,
            runtime.Access,
            runtime.Catalog,
            runtime.Definitions,
            Activation,
            () => runtime.Brain.Journal);
        Publications = new(
            writer,
            runtime.Access,
            runtime.Catalog,
            Procedures);
    }
}
