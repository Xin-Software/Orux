using System.Text.Json;
using Orux.Core;
using Elsa.Workflows.Models;

namespace Orux.Workflows;

public sealed partial class Execution
{
    private bool SettlementBookmark(
        Run run,
        Bookmark bookmark
    ) => bookmark.Name == WorkflowCancellation.SettlementBookmark &&
        catalog.DesignFor(run.WorkflowVersion) is { } graph &&
        (graph.Rows.Any(
            row => row.Id == bookmark.ActivityId && row.Kind == "Wait for settlement"
        ) ||
         ControlFlow.For(graph).RequiresSettlement.Contains(bookmark.ActivityId!));

    private bool OperationBookmark(
        Run run,
        Bookmark bookmark
    ) => bookmark.Name == WorkflowCancellation.OperationBookmark &&
        catalog.DesignFor(run.WorkflowVersion)?.Rows.Any(
            row => row.Id == bookmark.ActivityId && row.CancellationSources is { Length: > 0 }
        ) == true;

    private bool OperationReady(Run run, Bookmark bookmark)
    {
        if (!OperationBookmark(run, bookmark))
            return false;
        JsonElement payload = JsonSerializer.SerializeToElement(bookmark.Payload);
        if (!payload.TryGetProperty("visits", out JsonElement occurrences))
            return false;
        string[] visits = occurrences.Deserialize<string[]>()!;
        return visits.Length is > 0 and <= 256 && !visits.Any(
            visit => store.OperationUncertain(run.RunId, visit)
        );
    }

    private bool BackgroundBookmark(
        Run run,
        Bookmark bookmark
    ) => bookmark.Name == "BackgroundActivity" &&
        catalog.DesignFor(run.WorkflowVersion)?.Rows.Any(
            row => row.Id + "__operation" == bookmark.ActivityId
                && (row.CancellationSources is { Length: > 0 }
                || row.IsCustomAi)
        ) == true;

    private ResumeInput? ReceiptSource(
        Run run,
        Bookmark bookmark
    ) => bookmark.Name == ReceiptWait.BookmarkName
        ? resumeInputs.Values.SingleOrDefault(
            source => catalog.DesignFor(run.WorkflowVersion)?.Rows.Any(
                row => row.Id == bookmark.ActivityId && row.Kind == source.ActivityKind
            ) == true
        )
        : null;

    private bool ReceiptBookmark(Run run, Bookmark bookmark) =>
        ReceiptSource(run, bookmark) != null;
    private bool ReceiptReady(Run run, Bookmark bookmark) =>
        ReceiptSource(run, bookmark)?.Ready(run.RunId) == true;

    private bool KnownBookmarks(Run run, IEnumerable<Bookmark> bookmarks) =>
        blocks.HaveQuestions(run.RunId, OrdinaryVisits(run, bookmarks));

    private IEnumerable<string> OrdinaryVisits(Run run, IEnumerable<Bookmark> bookmarks) =>
        bookmarks.Where(
            b => !SettlementBookmark(run, b)
                && !OperationBookmark(run, b)
                && !BackgroundBookmark(run, b)
                && !ReceiptBookmark(run, b)
        ).Select(b => b.ActivityInstanceId!);

    private bool SettlementReady(
        Run run,
        IEnumerable<Bookmark> bookmarks
    ) => bookmarks.Any() && bookmarks.All(b => SettlementBookmark(run, b)) &&
        !calls.HasUnsettledChildren(run.RunId) && !store.Ambiguous(run.RunId);

    private bool MatchCalls(Run run, IEnumerable<Bookmark> bookmarks) =>
        bookmarks.All(b => calls.MatchesBookmark(run.RunId, b.ActivityInstanceId!, b.Id));
}
