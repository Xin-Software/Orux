using Run = Orux.Domain.Runs.Run;
using Orux.Application;
using Orux.Domain.Runs;

namespace Orux.Persistence.Sqlite;

internal sealed class SqliteRunStore(SqliteWriteContext db) : IRunStore
{
    /// <inheritdoc />
    public RunCapacity Capacity() => new(
        db.Scalar<long>($"SELECT count(*) FROM runs WHERE {SqliteExecutionStore.Unfinished}"),
        db.Scalar<long>("SELECT count(*) FROM runs"));

    /// <inheritdoc />
    public Run? Load(string owner, string id)
    {
        Row? row = db.Query<Row>(
            """
            SELECT workflow,version,prompt,key,fingerprint,session,policy_revision AS Policy,
                state,created FROM runs WHERE owner=@owner AND id=@id
            """,
            new { owner, id }).SingleOrDefault();
        if (row == null)
            return null;
        var input = new RunInput(
            row.Workflow,
            row.Version,
            row.Prompt,
            row.Key,
            row.Fingerprint,
            row.Session,
            row.Policy);
        return Run.Restore(id, owner, input, DateTimeOffset.Parse(row.Created), row.State);
    }

    /// <inheritdoc />
    public void Add(Run run)
    {
        RunInput input = run.Input;
        db.Execute(
            """
            INSERT INTO runs(id,owner,key,workflow,version,prompt,state,created,result,session,
                updated,fingerprint,policy_revision) VALUES(@Id,@Owner,@Key,@Workflow,
                @Version,@Prompt,@State,@Created,NULL,@Session,
                @Created,@Fingerprint,@PolicyRevision)
            """,
            new
            {
                run.Id,
                run.Owner,
                input.Key,
                input.Workflow,
                input.Version,
                input.Prompt,
                run.State,
                Created = run.Created.ToString("O"),
                input.Session,
                input.Fingerprint,
                input.PolicyRevision,
            });
    }

    /// <inheritdoc />
    public void Save(Run run)
    {
        if (run.State == run.OriginalState)
            return;
        int changed = db.Execute(
            """
            UPDATE runs SET state=@State,result=NULL,updated=@Updated
            WHERE owner=@Owner AND id=@Id AND state=@OriginalState
            """,
            new
            {
                run.Owner,
                run.Id,
                run.State,
                run.OriginalState,
                Updated = DateTimeOffset.UtcNow.ToString("O"),
            });
        if (changed != 1)
            throw new InvalidOperationException("Run changed during cancellation.");
    }

    private sealed class Row
    {
        public string Workflow { get; init; } = null!;
        public string Version { get; init; } = null!;
        public string Prompt { get; init; } = null!;
        public string Key { get; init; } = null!;
        public string Fingerprint { get; init; } = null!;
        public string? Session { get; init; }
        public string? Policy { get; init; }
        public string State { get; init; } = null!;
        public string Created { get; init; } = null!;
    }
}
