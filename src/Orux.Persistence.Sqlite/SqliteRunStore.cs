using Run = Orux.Domain.Runs.Run;
using Orux.Application;
using Orux.Domain.Runs;

namespace Orux.Persistence.Sqlite;

internal sealed class SqliteRunStore(SqliteWriteContext db) : IRunStore
{
    /// <inheritdoc />
    public RunCapacity Capacity() => new(
        db.Scalar<long>($"SELECT count(*) FROM runs WHERE {SqliteRunMetadataStore.Unfinished}"),
        db.Scalar<long>("SELECT count(*) FROM runs"));

    /// <inheritdoc />
    public Run? Load(string owner, string id)
        => string.IsNullOrWhiteSpace(owner)
            ? null
            : Restore(
                id,
                db.Query<Row>(
                    Columns + " WHERE id=@id AND owner=@owner",
                    new { owner, id }).SingleOrDefault());

    /// <inheritdoc />
    public Run LoadForUpdate(string id) =>
        Restore(id, db.Query<Row>(Columns + " WHERE id=@id", new { id }).SingleOrDefault())
        ?? throw new InvalidOperationException("Missing run during transition.");

    private const string Columns = """
        SELECT owner,workflow,version,prompt,key,fingerprint,session,policy_revision AS Policy,
            state,created FROM runs
        """;

    private static Run? Restore(string id, Row? row)
    {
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
        return Run.Restore(id, row.Owner, input, DateTimeOffset.Parse(row.Created), row.State);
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
            UPDATE runs SET state=@State,result=@Result,updated=@Updated
            WHERE owner=@Owner AND id=@Id AND state=@OriginalState
            """,
            new
            {
                run.Owner,
                run.Id,
                run.State,
                run.OriginalState,
                run.Result,
                Updated = DateTimeOffset.UtcNow.ToString("O"),
            });
        if (changed != 1)
            throw new InvalidOperationException("Run changed during transition.");
    }

    private sealed class Row
    {
        public string Owner { get; init; } = null!;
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
