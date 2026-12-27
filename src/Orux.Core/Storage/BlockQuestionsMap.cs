namespace Orux.Core.Storage;

/// <summary>Defines storage operations for block questions.</summary>
public abstract class BlockQuestionsMap
{
    /// <summary>Projects questions data from block questions.</summary>
    public sealed class QuestionsRow
    {
        /// <summary>Gets the answer.</summary>
        public string? Answer { get; init; }
        /// <summary>Gets the session.</summary>
        public string? Session { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
        /// <summary>Gets the expires.</summary>
        public string Expires { get; init; } = null!;
        /// <summary>Gets the kind.</summary>
        public string Kind { get; init; } = null!;
        /// <summary>Gets the description.</summary>
        public string Description { get; init; } = null!;
        /// <summary>Gets the created.</summary>
        public string Created { get; init; } = null!;
        /// <summary>Indicates whether response omitted applies.</summary>
        public bool ResponseOmitted { get; init; }
        /// <summary>Gets the version.</summary>
        public string Version { get; init; } = null!;
        /// <summary>Gets the block.</summary>
        public string Block { get; init; } = null!;
        /// <summary>Gets the title.</summary>
        public string Title { get; init; } = null!;
        /// <summary>Gets the options.</summary>
        public string Options { get; init; } = null!;
    }

    /// <summary>Projects answered data from block questions.</summary>
    public sealed class AnsweredRow
    {
        /// <summary>Gets the description.</summary>
        public string Description { get; init; } = null!;
        /// <summary>Gets the answer.</summary>
        public string Answer { get; init; } = null!;
    }

    /// <summary>Returns answered for block questions.</summary>
    public abstract List<AnsweredRow> Answered(string run);
    /// <summary>Returns expire executions for block questions.</summary>
    public abstract List<string> ExpireExecutions(string expires);
    /// <summary>Returns questions for block questions.</summary>
    public abstract List<QuestionsRow> Questions(string owner, string? id, string? run);
    /// <summary>Reads block questions data for have questions.</summary>
    public abstract object? ReadHaveQuestions(string run, string v);
    /// <summary>Reads block questions data for question answer.</summary>
    public abstract object? ReadQuestionAnswer(string visit);
    /// <summary>Reads block questions data for resolved visit.</summary>
    public abstract object? ReadResolvedVisit(string v, string run);
    /// <summary>Reads block questions data for respond.</summary>
    public abstract object? ReadRespond(string id, string owner);
    /// <summary>Inserts block questions data for stage question.</summary>
    public abstract int InsertStageQuestion(
        string id,
        string run,
        string block,
        string kind,
        string title,
        string description,
        string options,
        string created,
        string expires);
    /// <summary>Inserts block questions data for stage tool approval.</summary>
    public abstract int InsertStageToolApproval(
        string id,
        string run,
        string block,
        string title,
        string description,
        string options,
        string created,
        string expires,
        string visit);
    /// <summary>Updates block questions data for cancel visit.</summary>
    public abstract int UpdateCancelVisit(string run, string visit);
    /// <summary>Updates block questions data for close interaction.</summary>
    public abstract int UpdateCloseInteraction(string run, string state);
    /// <summary>Updates block questions data for respond.</summary>
    public abstract int UpdateRespond(string id, string response, string key, string owner);
    /// <summary>Updates block questions data for wait questions.</summary>
    public abstract int UpdateWaitQuestions(string v, string runId);
}
