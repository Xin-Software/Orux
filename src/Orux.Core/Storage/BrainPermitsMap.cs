namespace Orux.Core.Storage;

internal abstract class BrainPermitsMap
{
    internal sealed class PermitsRow
    {
        internal string? Environment { get; init; }
        internal string? Revision { get; init; }
        internal long? Expires { get; init; }
        internal string Workflow { get; init; } = null!;
        internal string Version { get; init; } = null!;
    }

    internal abstract List<PermitsRow> Permits(string brain, string? version, long offset);
    internal abstract int DeletePermitTask(string brain, string workflow, string version);
    internal abstract int InsertPermitTask(
        string brain,
        string workflow,
        string version,
        string? environment,
        string? revision,
        long? expires);
}
