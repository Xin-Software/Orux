using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteAccounting
{
    // Update the current activity in the admission transaction. No prompt text is required.
    internal void RecordWindow(string run, string? visit, string attempt, OutputLimit output)
    {
        if (output.Sections is { } report)
            writer.Usage.Attempts.RecordWindow(
                attempt,
                System.Text.Json.JsonSerializer.Serialize(report));
        if (visit == null || output.Context is not { } context)
            return;
        writer.Execution.ActivityOccurrences.UpdateRecordWindow(
            run,
            visit,
            attempt,
            context.Estimate,
            context.Window);
    }
}
