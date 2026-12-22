using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteAccounting
{
    // Update the current activity in the admission transaction. No prompt text is required.
    private void RecordWindow(string run, string? visit, string attempt, OutputLimit output)
    {
        if (output.Sections is { } report)
            writer.Exec(
                "INSERT INTO section_reports VALUES($0,$1)",
                attempt,
                System.Text.Json.JsonSerializer.Serialize(report)
            );
        if (visit == null || output.Context is not { } context)
            return;
        writer.Exec(
            """
            UPDATE activity_occurrences SET provenance=json_set(
                coalesce(provenance,'{}'),'$.modelWindow',json_object(
                    'attempt',$2,'estimatedInput',$3,'limit',$4,'estimatedRemaining',$4-$3))
            WHERE run=$0 AND visit=$1
            """,
            run,
            visit,
            attempt,
            context.Estimate,
            context.Window
        );
    }
}
