namespace Orux.Core.Storage;

internal abstract class BlockQuestionsMap
{
    internal sealed class QuestionsRow
    {
        internal string? Answer { get; init; }
        internal string? Session { get; init; }
        internal string Id { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal string Expires { get; init; } = null!;
        internal string Kind { get; init; } = null!;
        internal string Description { get; init; } = null!;
        internal string Created { get; init; } = null!;
        internal bool ResponseOmitted { get; init; }
        internal string Version { get; init; } = null!;
        internal string Block { get; init; } = null!;
        internal string Title { get; init; } = null!;
        internal string Options { get; init; } = null!;
    }

    internal sealed class AnsweredRow
    {
        internal string Description { get; init; } = null!;
        internal string Answer { get; init; } = null!;
    }

    internal abstract List<AnsweredRow> Answered(string run);
    internal abstract List<string> ExpireExecutions(string expires);
    internal abstract List<QuestionsRow> Questions(string owner, string? id, string? run);
    internal abstract object? ReadHaveQuestions(string run, string v);
    internal abstract object? ReadQuestionAnswer(string visit);
    internal abstract object? ReadResolvedVisit(string v, string run);
    internal abstract object? ReadRespond(string id, string owner);
    internal abstract int InsertStageQuestion(
        string id,
        string run,
        string block,
        string kind,
        string title,
        string description,
        string options,
        string created,
        string expires);
    internal abstract int InsertStageToolApproval(
        string id,
        string run,
        string block,
        string title,
        string description,
        string options,
        string created,
        string expires,
        string visit);
    internal abstract int UpdateCancelVisit(string run, string visit);
    internal abstract int UpdateCloseInteraction(string run, string state);
    internal abstract int UpdateRespond(string id, string response, string key, string owner);
    internal abstract int UpdateWaitQuestions(string v, string runId);
}
