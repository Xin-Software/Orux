namespace Orux.Persistence.Sqlite;

internal sealed class BlockQuestionsMap(SqliteWriteContext db)
{
    internal sealed class QuestionsRow
    {
        internal string? Answer { get; init; }
        internal string? Session { get; init; }
        internal string Id { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal string Expires { get; init; } = null!;
        internal string Kind { get; init; } = null!;
        internal string Description { get; init; } = null!;
        internal string Created { get; init; } = null!;
        internal bool ResponseOmitted { get; init; }
        internal string Version { get; init; } = null!;
        internal string Block { get; init; } = null!;
        internal string Title { get; init; } = null!;
        internal string Options { get; init; } = null!;
    }

    internal sealed class AnsweredRow
    {
        internal string Description { get; init; } = null!;
        internal string Answer { get; init; } = null!;
    }

    internal List<AnsweredRow> Answered(string run) =>
        db.Query<AnsweredRow>(
            """
            SELECT description, CASE WHEN octet_length(answer)>32768 THEN
                '[Large response omitted]' ELSE answer END AS Answer FROM block_questions
            WHERE run=@run AND state='resolved' ORDER BY rowid
            """,
            new { run });

    internal List<string> ExpireExecutions(string expires) =>
        db.Query<string>(
            """
            SELECT run FROM block_questions WHERE state='pending' AND expires<=@expires LIMIT 16
            """,
            new { expires });

    internal List<QuestionsRow> Questions(string owner, string? id, string? run) =>
        db.Query<QuestionsRow>(
            """
            SELECT q.id,q.run,q.kind,q.title,q.description,q.options,q.state, CASE WHEN @id IS
                NOT NULL OR octet_length(q.answer)<=32768 THEN q.answer END AS Answer,
            q.created,q.expires,q.block,r.version, @id IS NULL AND
                    coalesce(octet_length(q.answer)>32768,0) AS ResponseOmitted,root.session
            FROM block_questions q
            JOIN runs r ON r.id=q.run
            LEFT JOIN invocations i ON i.child=r.id
            JOIN runs root ON root.id=coalesce(i.root,r.id) AND root.owner=r.owner
            WHERE q.state!='staged'
            AND r.owner=@owner AND (@id IS NULL OR q.id=@id)
            AND (@run IS NULL OR q.run IN (SELECT child FROM run_tree WHERE ancestor=@run))
            ORDER BY (q.state='pending') DESC,q.rowid LIMIT 256
            """,
            new { owner, id, run });

    internal object? ReadHaveQuestions(string run, string v) =>
        db.Scalar(
            """
            SELECT id FROM block_questions q WHERE run=@run AND visit=@v
            AND NOT EXISTS (SELECT 1 FROM tool_approvals a
                            WHERE a.visit=q.id AND call IS NOT NULL)
            """,
            new { run, v });

    internal object? ReadQuestionAnswer(string visit) =>
        db.Scalar(
            """
            SELECT answer FROM block_questions WHERE id=@visit AND state='resolved'
            """,
            new { visit });

    internal object? ReadResolvedVisit(string v, string run) =>
        db.Scalar(
            """
            SELECT id FROM block_questions q WHERE visit=@v AND run=@run AND state='resolved'
                AND NOT EXISTS (SELECT 1 FROM tool_approvals a WHERE a.visit=q.id AND a.call IS
                NOT NULL)
            """,
            new { v, run });

    internal object? ReadRespond(string id, string owner) =>
        db.Scalar(
            "SELECT key FROM block_questions WHERE id=@id AND actor=@owner",
            new { id, owner });

    internal int InsertStageQuestion(
        string id,
        string run,
        string block,
        string kind,
        string title,
        string description,
        string options,
        string created,
        string expires) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO block_questions(id, run, block, kind, title, description,
                options, state, answer, key, actor, created, expires, visit) VALUES(@id,@run,
                @block,@kind,@title,@description,@options,'staged',NULL,NULL,NULL,@created,
                @expires,@id)
            """,
            new { id, run, block, kind, title, description, options, created, expires });

    internal int InsertStageToolApproval(
        string id,
        string run,
        string block,
        string title,
        string description,
        string options,
        string created,
        string expires,
        string visit) =>
        db.Execute(
            """
            INSERT INTO block_questions(id, run, block, kind, title, description, options,
                state, answer, key, actor, created, expires, visit) VALUES(@id,@run,@block,
                'confirm',@title,@description,@options,'staged',NULL,NULL,NULL,@created,
                @expires,@visit)
            """,
            new { id, run, block, title, description, options, created, expires, visit });

    internal int UpdateCancelVisit(string run, string visit) =>
        db.Execute(
            """
            UPDATE block_questions SET state='cancelled' WHERE run=@run AND visit=@visit AND
                state IN ('staged','pending')
            """,
            new { run, visit });

    internal int UpdateCloseInteraction(string run, string state) =>
        db.Execute(
            """
            UPDATE block_questions SET state=@state WHERE run=@run AND state IN ('staged',
                'pending')
            """,
            new { run, state });

    internal int UpdateRespond(string id, string response, string key, string owner) =>
        db.Execute(
            """
            UPDATE block_questions SET answer=@response,state='resolved',key=@key,actor=@owner
                WHERE id=@id
            """,
            new { id, response, key, owner });

    internal int UpdateWaitQuestions(string v, string runId) =>
        db.Execute(
            """
            UPDATE block_questions SET state='pending' WHERE visit=@v AND run=@runId AND
                state='staged'
            """,
            new { v, runId });
}
