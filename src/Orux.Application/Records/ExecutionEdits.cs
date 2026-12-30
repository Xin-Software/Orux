namespace Orux.Application.Records;

internal static class ExecutionEdits
{
    // A timeout preserves an earlier refusal. Invalid call output overrides it.
    internal static void RecordTimeout(this IRunMetadataStore store, string run) =>
        store.TrySetReason(run, "workflow_timeout");

    internal static void RecordInvalidOutput(this IRunMetadataStore store, string run) =>
        store.ReplaceReason(run, "call_output_invalid");
}
