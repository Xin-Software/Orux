namespace Orux.Application.Persistence;

/// <summary>Reads interaction projections.</summary>
public interface IInteractionReader
{
    /// <summary>Returns answered for block questions.</summary>
    List<AnsweredProjection> Answered(string run);
    /// <summary>Returns expire executions for block questions.</summary>
    List<string> ExpireExecutionsBlockQuestions(string expires);
    /// <summary>Returns questions for block questions.</summary>
    List<QuestionsProjection> Questions(string owner, string? id, string? run);
    /// <summary>Pending question id.</summary>
    string? PendingQuestionId(string run, string v);
    /// <summary>Reads block questions data for question answer.</summary>
    string? ReadQuestionAnswer(string visit);
    /// <summary>Reads block questions data for resolved visit.</summary>
    string? ReadResolvedVisit(string v, string run);
    /// <summary>Response key.</summary>
    string? ResponseKey(string id, string owner);
}

/// <summary>Persists interaction changes in the command transaction.</summary>
public interface IInteractionStore : IInteractionReader
{
    /// <summary>Stage question.</summary>
    int StageQuestion(
        string id,
        string run,
        string block,
        string kind,
        string title,
        string description,
        string options,
        string created,
        string expires);
    /// <summary>Stage approval question.</summary>
    void StageApprovalQuestion(
        string id,
        string run,
        string block,
        string title,
        string description,
        string options,
        string created,
        string expires,
        string visit);
    /// <summary>Cancel questions.</summary>
    bool CancelQuestions(string run, string visit);
    /// <summary>Close interaction.</summary>
    bool CloseInteraction(string run, string state);
    /// <summary>Resolve question.</summary>
    void ResolveQuestion(string id, string response, string key, string owner);
    /// <summary>Publish question.</summary>
    bool PublishQuestion(string v, string runId);
}
