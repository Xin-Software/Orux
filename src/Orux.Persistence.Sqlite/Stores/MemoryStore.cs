using Orux.Application;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class MemoryStore(SqliteWriteContext db)
{
    internal OperatorMemoriesMap OperatorMemories { get; } = new(db);
    internal MemoryRevisionsMap MemoryRevisions { get; } = new(db);
    internal MemorySearchMap MemorySearch { get; } = new(db);

    internal MemoryRevision Save(string owner, string run, string text, long expectedRevision)
    {
        if (db.Execution.Runs.FindSourceRun(owner, run) == null)
            throw new ApiError(404, "unknown_run");
        OperatorMemories.Insert(run);
        if (OperatorMemories.AdvanceRevision(run, expectedRevision) != 1)
            throw new ApiError(409, "memory_conflict");
        long revision = expectedRevision + 1;
        long id = OperatorMemories.GetIdByRun(run);
        MemoryRevisions.Insert(id, revision, text);
        MemorySearch.Insert(id, text);
        return new MemoryRevision(run, revision);
    }

    /// <summary>Removes the saved text and its revisions without changing the source run.</summary>
    internal MemoryRevision Forget(string owner, string run, long expectedRevision) =>
        db.Commands.Send<ForgetMemoryCommand, MemoryRevision>(
            new ForgetMemoryCommand(owner, run, expectedRevision)).Value;

    /// <summary>Finds current operator memories by literal phrase or recent activity.</summary>
    internal MemoryPage Search(
        string owner,
        string query,
        string? run,
        long offset,
        int pageSize = 25)
    {
        if (query.Contains('\0'))
            throw new ApiError(422, "invalid_query");
        bool recent = string.IsNullOrWhiteSpace(query);
        string phrase = "\"" + query.Replace("\"", "\"\"") + "\"";
        List<OperatorMemory> matches;
        lock (db.Sync)
            matches = OperatorMemories.SearchMemories(
                          owner,
                          run,
                          offset,
                          recent,
                          phrase,
                          pageSize + 1)
                .Select(row => new OperatorMemory(
                    row.Run,
                    row.Session,
                    row.Revision,
                    row.Content,
                    row.Created))
                .ToList();
        if (matches.Count <= pageSize)
            return new(matches, null);
        matches.RemoveAt(pageSize);
        return new(matches, offset + pageSize);
    }

    /// <summary>Saves an operator memory against its source execution.</summary>
    internal MemoryRevision SaveMemory(
        Catalog catalog,
        string owner,
        string run,
        string text,
        long expectedRevision)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 2048 || text.Contains('\0'))
            throw new ApiError(422, "invalid_memory");
        catalog.Secrets.Reject(text);
        return db.Commands.Send<SaveMemoryCommand, MemoryRevision>(
            new SaveMemoryCommand(owner, run, text, expectedRevision)).Value;
    }

    internal void Initialize()
    {
        db.Execute(
            """
            CREATE TABLE IF NOT EXISTS operator_memories(
                id INTEGER PRIMARY KEY,
                run TEXT NOT NULL UNIQUE REFERENCES runs(id),
                revision INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS memory_revisions(
                memory INTEGER NOT NULL REFERENCES operator_memories(id),
                revision INTEGER NOT NULL,
                document TEXT NOT NULL CHECK(json_valid(document)),
                created TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                PRIMARY KEY(memory,revision)
            );
            CREATE VIRTUAL TABLE IF NOT EXISTS memory_search USING fts5(content);
            """);
    }
}

internal sealed record ForgetMemoryCommand(
    string Owner,
    string Run,
    long ExpectedRevision)
    : ICommand<MemoryRevision>;

internal sealed class ForgetMemoryHandler(MemoryStore ledger)
    : CommandHandler<ForgetMemoryCommand, MemoryRevision>
{
    /// <inheritdoc />
    protected override MemoryRevision Execute(ForgetMemoryCommand message)
    {
        long id = ledger.OperatorMemories.FindVisibleId(
                        message.Owner,
                        message.Run,
                        message.ExpectedRevision) ?? throw new ApiError(409, "memory_conflict");
        ledger.MemorySearch.Delete(id);
        ledger.MemoryRevisions.Delete(id);
        // Preserve the revision so an old edit cannot recreate forgotten content.
        ledger.OperatorMemories.MarkForgotten(id);
        return new MemoryRevision(message.Run, message.ExpectedRevision + 1);
    }
}

internal sealed record SaveMemoryCommand(
    string Owner,
    string Run,
    string Text,
    long ExpectedRevision)
    : ICommand<MemoryRevision>;

internal sealed class SaveMemoryHandler(MemoryStore ledger)
    : CommandHandler<SaveMemoryCommand, MemoryRevision>
{
    /// <inheritdoc />
    protected override MemoryRevision Execute(SaveMemoryCommand message)
    {
        return ledger.Save(message.Owner, message.Run, message.Text, message.ExpectedRevision);
    }
}
