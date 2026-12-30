using RunCapacity = Orux.Domain.Runs.RunCapacity;
using Aggregate = Orux.Domain.Runs.Run;

namespace Orux.Application;

/// <summary>Projects owner-scoped run contracts without loading aggregates.</summary>
public interface IRunReader
{
    /// <summary>Returns the complete run, including checkout and completion details.</summary>
    Run? Get(string owner, string id);

    /// <summary>Returns the latest 100 runs with bounded result previews.</summary>
    List<Run> List(string owner);

    /// <summary>Finds the submission that reserved the owner's idempotency key.</summary>
    PriorSubmission? Prior(string owner, string key);
}

/// <summary>Associates the original request fingerprint with its current result.</summary>
public sealed record PriorSubmission(string Fingerprint, Run Run);

/// <summary>Loads and persists run aggregates inside the command transaction.</summary>
public interface IRunStore
{
    /// <summary>Reads active and retained counts for the admission policy.</summary>
    RunCapacity Capacity();

    /// <summary>Loads a run only if the principal owns it.</summary>
    Aggregate? Load(string owner, string id);

    /// <summary>Loads an internal scheduler target inside the current transaction.</summary>
    Aggregate LoadForUpdate(string id);

    /// <summary>Inserts the newly admitted aggregate.</summary>
    void Add(Aggregate run);

    /// <summary>Persists the lifecycle transition of a loaded run.</summary>
    void Save(Aggregate run);
}

/// <summary>Projects the work available to the scheduler and recovery process.</summary>
public interface IRunDispatchReader
{
    /// <summary>Returns the next eligible run under the dispatch transaction.</summary>
    (Run Run, string Prompt)? Next(bool foreground, bool? discovery, bool allowStart);

    /// <summary>Returns a remote operation that is due for polling.</summary>
    (Run Run, string Id, string Revision, int Polls)? DueExternal(string due);

    /// <summary>Lists unfinished runs that were executing at shutdown.</summary>
    List<Run> RunningRecoveries();

    /// <summary>Lists suspended runs.</summary>
    List<Run> Suspended();
}

internal static class RunLookup
{
    internal static Run RequireRun(this IRunReader reader, string owner, string id) =>
        reader.Get(owner, id) ?? throw new Orux.Contracts.ApiError(404, "unknown_run");
}
