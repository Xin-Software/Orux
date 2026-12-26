namespace Orux.Core;

// The ledger creates this scope only after checking the active call under its writer lock.
internal interface IShellScope
{
    IRecordReader Reader { get; }
    object Work(ListWork query);
    object Interactions(ListInteractions query);
    object Workflows(ListWorkflows query);
    object Delegate(DelegateTask command);
    object Observe(ReportEffect command);
    object Predict(PredictAction command);
}

internal static class ExecutionRequests
{
    internal static object Handle(IShellScope scope, IShellRequest request) => request switch
    {
        ListWork work => scope.Work(work),
        ListInteractions list => scope.Interactions(list),
        ListWorkflows list => scope.Workflows(list),
        IShellQuery query => new RecordQueries(scope.Reader).Shell(query),
        PredictAction action => scope.Predict(action),
        DelegateTask task => scope.Delegate(task),
        ReportEffect report => scope.Observe(report),
        _ => throw new ApiError(403, "forbidden"),
    };
}

internal sealed record DocumentMatches(
    IReadOnlyList<StoredDocument> Items,
    bool SemanticComplete);

internal sealed record FindDocuments(
    string Text,
    bool Personal,
    string? Name,
    string? Model,
    float[]? Vector,
    bool Follow);
